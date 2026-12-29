using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace ProjectVault;

internal record Entry(string Relative,long Size,long Stamp,string Digest);
internal record CleanupResult(int Count,int Skipped,long Saved,int Direct,string? Warning=null);
internal record Receipt(string Id,string Root,DateTime When,string ArchiveHash,string Label,string? SleepPath,long PackageSize)
{
    public long Removed {get;set;}
    public int Count {get;set;}
    public int Skipped {get;set;}
    public bool Finished {get;set;}
    public bool Restored {get;set;}
    public string Level {get;init;}="Standard";
    public bool Permanent => Level is nameof(CleanupLevel.Purge) or "Intermediate";
    public long RestoredBytes {get;set;}
    public string Package => Path.Combine(Root,Disk.VaultName,Id+".zip");
    public bool Exists => !Permanent&&File.Exists(Package);
}
internal class Recovery(string appData)
{
    readonly string ledger=Path.Combine(appData,"Records");
    string Index(string id)=>Path.Combine(ledger,id+".json");
    void Save(Receipt r)
    {
        Directory.CreateDirectory(ledger);
        string path=Index(r.Id);
        string tmp=path+"."+Guid.NewGuid().ToString("N");
        using(var stream=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        { JsonSerializer.Serialize(stream,r);stream.Flush(true); }
        File.Move(tmp,path,true);
    }
    public List<Receipt> History(string root)=>History(new HashSet<string>(StringComparer.OrdinalIgnoreCase){root});
    public List<Receipt> History(IReadOnlySet<string> roots)
    {
        List<Receipt> result=[];
        if(Directory.Exists(ledger))
            foreach(var path in Directory.EnumerateFiles(ledger,"*.json"))
                try {
                    var r=JsonSerializer.Deserialize<Receipt>(File.ReadAllText(path));
                    if(r!=null&&Guid.TryParseExact(r.Id,"N",out _)&&roots.Contains(r.Root))result.Add(r);
                } catch(Exception e) when(e is IOException or JsonException or UnauthorizedAccessException){}
        return result.OrderByDescending(x=>x.When).ToList();
    }

    [DllImport("kernel32.dll",EntryPoint="CreateFileW",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern SafeFileHandle OpenDelete(string file,uint desired,uint share,IntPtr security,uint creation,uint flags,IntPtr template);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool SetFileInformationByHandle(SafeFileHandle h,int info,ref int value,uint size);
    static string Hash(Stream s)=>Convert.ToHexString(SHA256.HashData(s));
    static void Recheck(Project p,Candidate c)
    {
        Disk.Guard(c.Path,true);
        var f=new FileInfo(c.Path);
        if(!c.Path.StartsWith(p.Path+"\\",StringComparison.OrdinalIgnoreCase)||CodexCatalog.Protected(c.Path)||Recognition.Boundary(c.Path)!=null||
           f.Length!=c.Size || f.LastWriteTimeUtc.Ticks!=c.Stamp || !Disk.SingleStream(c.Path) ||
           (c.Artifact!=null?Artifact.Identify(f,DateTime.UtcNow)!=c.Artifact:!Disk.CacheStillMatches(c)))
            throw new IOException("文件或关联产物已变化，请重新扫描。");
    }
    static bool RemoveVerified(Project p,Candidate c,Entry? e)
    {
        Recheck(p,c);
        // Read and mark for deletion using the SAME exclusive handle. No pathname deletion.
        using var h=OpenDelete(Disk.NativePath(c.Path),0x80010000,0,IntPtr.Zero,3,0x00200000,IntPtr.Zero);
        if(h.IsInvalid || Disk.FileKey(h)!=c.Key)return false;
        using var stream=new FileStream(h,FileAccess.Read);
        if(e!=null && Hash(stream)!=e.Digest)return false;
        int yes=1;
        return SetFileInformationByHandle(h,4,ref yes,4);
    }
    static string SafePath(string root,string rel)
    {
        if(Path.IsPathRooted(rel)||rel.Split('\\','/').Any(s=>s is "." or ".." or "" || s.Contains(':')))throw new IOException("恢复路径无效。");
        string path=Path.GetFullPath(Path.Combine(root,rel));
        if(!path.StartsWith(Path.TrimEndingDirectorySeparator(root)+"\\",StringComparison.OrdinalIgnoreCase))throw new IOException("恢复路径越界。");
        return path;
    }
    static void CheckPackage(ZipArchive zip,List<Entry> list)
    {
        for(int i=0;i<list.Count;i++){
            var entry=zip.GetEntry($"data/{i}")??throw new IOException("恢复包缺少条目。");
            using var s=entry.Open();
            if(entry.Length!=list[i].Size||Hash(s)!=list[i].Digest)throw new IOException("恢复包校验失败。");
        }
    }
    Receipt Purge(string root,string label,List<(Project p,Candidate c)> jobs,Action<string>? progress,bool intermediate=false)
    {
        var r=new Receipt(Guid.NewGuid().ToString("N"),root,DateTime.Now,"",label,null,0){Level=intermediate?"Intermediate":nameof(CleanupLevel.Purge)};
        Save(r);
        for(int i=0;i<jobs.Count;i++){
            if(i%100==0)progress?.Invoke($"正在彻底删除文件 {i+1} / {jobs.Count}");
            var (p,c)=jobs[i];
            try{
                using var segment=intermediate&&c.Category==Artifact.Frames?Artifact.HoldSegment(c):null;
                if(RemoveVerified(p,c,null)){r.Count++;r.Removed+=c.Size;}
            }catch(Exception e)when(e is IOException or UnauthorizedAccessException){}
        }
        r.Skipped=jobs.Count-r.Count;r.Finished=true;
        Save(r);return r;
    }
    // Use separate receipts so restoring a ZIP cannot imply that intermediate files were restored.
    public CleanupResult Execute(Inventory scan,List<int> indices,bool sleep,Action<string>? progress,CleanupLevel level,IReadOnlySet<string>? options)
    {
        if(scan.All)throw new IOException("请按项目处理。");
        Receipt? direct=null;
        int caches=0;
        if(level==CleanupLevel.Deep){
            var projects=indices.Distinct().Select(i=>scan.Items[i].Expanded(level,options)).ToArray();
            var jobs=projects.SelectMany(p=>p.Candidates.Where(c=>c.Artifact!=null).Select(c=>(p,c))).ToList();
            if(jobs.Count>0){
                if(sleep)throw new IOException("休眠不能直接删除中间产物。");
                Disk.RootOK(scan.Root);
                var label=string.Join("、",jobs.Select(j=>j.p).Distinct().Select(p=>p.Name));
                direct=Purge(scan.Root,label,jobs,progress,true);
                caches=projects.Sum(p=>p.Count)-jobs.Count;
                if(caches==0)return new(direct.Count,direct.Skipped,direct.Removed,direct.Count);
            }
        }
        try{
            var r=Pack(scan,indices,sleep,progress,level,options);
            int removed=direct?.Count??0;
            return new(r.Count+removed,r.Skipped+(direct?.Skipped??0),r.Removed-r.PackageSize+(direct?.Removed??0),r.Permanent?r.Count:removed);
        }catch(Exception e)when(direct!=null&&e is IOException or UnauthorizedAccessException or InvalidDataException){
            return new(direct.Count,direct.Skipped+caches,direct.Removed,direct.Count,"缓存阶段未完成。"+e.Message);
        }
    }
    public Receipt Pack(Inventory scan,List<int> indices,bool sleep,Action<string>? progress=null,CleanupLevel level=CleanupLevel.Standard,IReadOnlySet<string>? options=null)
    {
        if(scan.All)throw new IOException("批量计划必须按项目保存。");
        if(!Enum.IsDefined(level)||(sleep&&level==CleanupLevel.Purge))throw new IOException("休眠必须保留恢复包，请检查清理等级。");
        Disk.RootOK(scan.Root);
        var ps=indices.Distinct().Select(i=>level==CleanupLevel.Deep?scan.Items[i].Caches():scan.Items[i].Expanded(level,options)).Where(p=>p.Count>0).ToArray();
        if(ps.Length==0 || (sleep&&ps.Length!=1))throw new IOException("没有可处理的文件。");
        var jobs=ps.SelectMany(p=>p.Candidates.Select(c=>(p,c))).ToList();
        var root=scan.Root;
        var label=string.Join("、",ps.Select(p=>p.Name));
        if(level==CleanupLevel.Purge)return Purge(root,label,jobs,progress);
        var dir=Path.Combine(root,Disk.VaultName);
        Directory.CreateDirectory(dir);Disk.Guard(dir);
        var id=Guid.NewGuid().ToString("N");
        string package=Path.Combine(dir,id+".zip");
        long available=new DriveInfo(Path.GetPathRoot(dir)!).AvailableFreeSpace;
        if(available<jobs.Sum(x=>x.c.Size)+16L*1024*1024)throw new IOException("同盘空间不足以安全地先写入恢复包。请减少项目数量。");
        List<Entry> list=[];
        var saved=new List<(Project p,Candidate c)>();
        Receipt? r=null;
        using var file=new FileStream(package,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None);
        try{
            using(var zip=new ZipArchive(file,ZipArchiveMode.Create,true)){
                for(int i=0;i<jobs.Count;i++){
                    var (p,c)=jobs[i];
                    if(i%100==0)progress?.Invoke($"正在备份缓存 {i+1} / {jobs.Count}");
                    FileStream? input=null;
                    try{
                        Recheck(p,c);
                        input=new FileStream(c.Path,FileMode.Open,FileAccess.Read,FileShare.Read);
                        if(Disk.FileKey(input.SafeFileHandle)!=c.Key){input.Dispose();continue;}
                    }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){input?.Dispose();continue;}
                    using(input){
                        var digest=Hash(input);input.Position=0;
                        using var dest=zip.CreateEntry($"data/{list.Count}",CompressionLevel.Optimal).Open();
                        input.CopyTo(dest);
                        list.Add(new(Path.GetRelativePath(root,c.Path),c.Size,c.Stamp,digest));
                        saved.Add((p,c));
                    }
                }
                using var meta=zip.CreateEntry("manifest.json").Open();
                JsonSerializer.Serialize(meta,list);
            }
            file.Flush(true);
            if(list.Count==0)throw new IOException("缓存正在使用或已发生变化，没有清理任何文件。");
            if(file.Length>=list.Sum(e=>e.Size))throw new IOException("恢复包大于或等于原始缓存，本次未清理。");
            progress?.Invoke("正在逐个解压并校验恢复包…");
            file.Position=0;
            using(var zip=new ZipArchive(file,ZipArchiveMode.Read,true))CheckPackage(zip,list);
            file.Position=0;
            var receipt=new Receipt(id,root,DateTime.Now,Hash(file),label,sleep?ps[0].Path:null,file.Length){Level=level.ToString()};
            Save(receipt);r=receipt; // Recovery is available even if execution is interrupted.
            progress?.Invoke("校验通过，正在核对原文件并清理…");
            for(int i=0;i<saved.Count;i++)
            {
                var (p,c)=saved[i];
                try{if(RemoveVerified(p,c,list[i])){r.Count++;r.Removed+=c.Size;}}
                catch(Exception e)when(e is IOException or UnauthorizedAccessException){}
            }
            r.Skipped=jobs.Count-r.Count;r.Finished=true;
            Save(r);return r;
        } finally {
            file.Dispose();
            if(r==null)File.Delete(package); // Only the newly created, uncommitted ZIP.
        }
    }

    public (int restored,int conflicts) Restore(Receipt r,Action<string>? progress=null)
    {
        if(r.Permanent)throw new IOException("彻底删除没有恢复包。");
        Disk.RootOK(r.Root);Disk.Guard(r.Package,true);
        using var file=File.OpenRead(r.Package);
        progress?.Invoke("正在核对恢复包…");
        if(Hash(file)!=r.ArchiveHash)throw new IOException("恢复包内容已变化，已停止。");
        file.Position=0;
        using var zip=new ZipArchive(file,ZipArchiveMode.Read);
        using var meta=zip.GetEntry("manifest.json")!.Open();
        var list=JsonSerializer.Deserialize<List<Entry>>(meta)!;
        CheckPackage(zip,list);
        int ok=0,conflict=0;
        for(int i=0;i<list.Count;i++){
            var e=list[i];var path=SafePath(r.Root,e.Relative);
            if(i%100==0)progress?.Invoke($"正在恢复 {i+1} / {list.Count}");
            try{
                var parent=Path.GetDirectoryName(path)!;
                Disk.Guard(parent);
                if(File.Exists(path)){
                    Disk.Guard(path,true);
                    using var existing=File.OpenRead(path);
                    if(Hash(existing)!=e.Digest)conflict++;
                    continue;
                }
                var tmp=Path.Combine(parent,".pv-"+Guid.NewGuid().ToString("N")+".tmp");
                using(var output=new FileStream(tmp,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){
                    using var stream=zip.GetEntry($"data/{i}")!.Open();
                    stream.CopyTo(output);output.Flush(true);output.Position=0;
                    if(Hash(output)!=e.Digest)throw new IOException("还原校验失败。");
                }
                File.SetLastWriteTimeUtc(tmp,new DateTime(e.Stamp,DateTimeKind.Utc));
                File.Move(tmp,path,false);ok++;r.RestoredBytes+=e.Size;
            }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){conflict++;}
        }
        r.Restored=conflict==0;Save(r);return(ok,conflict);
    }
}
