using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace ProjectVault;

internal enum CleanupLevel { Standard, Deep, Purge }
internal record Candidate(string Path, long Size, long Stamp, string Category, string Key,string Origin,string OriginKind,Artifact? Artifact=null)
{
    public bool KeepInDeep {get;set;}
    public string? SegmentKey {get;set;}
}
internal class Project(string path,string kind)
{
    public string Path {get;} = path;
    public string? DisplayName {get;init;}
    public string? Problem {get;init;}
    public string Name => DisplayName ?? new DirectoryInfo(Path).Name;
    public string Kind {get;} = kind;
    public HashSet<string> Types {get;}=[];
    public Dictionary<string,KeptGroup> Preserved {get;}=[];
    public KeptGroup Group(string name){
        if(!Preserved.TryGetValue(name,out var group))Preserved[name]=group=new(name,Recognition.Reason(name));
        return group;
    }
    public long Bytes {get;set;}
    public int Files {get;set;}
    public DateTime Last {get;set;} = DateTime.MinValue;
    public long Packs {get;set;}
    [JsonIgnore] public List<Candidate> Candidates {get;private set;} = [];
    [JsonIgnore] public List<Candidate> Additional {get;} = [];
    [JsonIgnore] public List<Candidate> Artifacts {get;} = [];
    public Project Caches(){
        var copy=(Project)MemberwiseClone();
        copy.Candidates=[..Candidates,..Additional];
        return copy;
    }
    public Project Expanded(CleanupLevel level=CleanupLevel.Deep,IReadOnlySet<string>? options=null){
        if(level==CleanupLevel.Standard)return this;
        var copy=Caches();
        copy.Candidates.AddRange(Artifacts.Where(c=>{
            var a=c.Artifact!;
            if(level==CleanupLevel.Deep&&(c.KeepInDeep||a.Category==Artifact.Logs))return false;
            return a.Option==null||(options?.Contains(a.Option)??a.Category==Artifact.Frames);
        }));
        return copy;
    }
    public object Choices => Artifacts.Where(c=>c.Artifact!.Option!=null)
        .GroupBy(c=>c.Artifact!.Option).Select(g=>{
            var deep=g.Where(c=>!c.KeepInDeep&&c.Category==Artifact.Frames).ToArray();
            int parts=g.Count(c=>c.Path.EndsWith(".mp4",StringComparison.OrdinalIgnoreCase));
            return new {path=g.Key,name=g.First().Category,auto=g.First().Category==Artifact.Frames,bytes=g.Sum(c=>c.Size),count=g.Count(),
                deepBytes=deep.Sum(c=>c.Size),deepCount=deep.Length,parts,keptFrames=g.Count()-deep.Length-parts};
        });
    object Summary(CleanupLevel level){
        var p=Expanded(level,new HashSet<string>());
        return new {p.Ready,p.Count,p.Groups,cacheBytes=Ready+Additional.Sum(c=>c.Size)};
    }
    public object Deep => Summary(CleanupLevel.Deep);
    public object Purge => Summary(CleanupLevel.Purge);
    public long Ready => Candidates.Sum(x=>x.Size);
    public int Count => Candidates.Count;
    public object Groups => Candidates.GroupBy(x=>x.Category).Select(g=>new {name=g.Key,reason=Recognition.Reason(g.Key),bytes=g.Sum(c=>c.Size),count=g.Count()});
}
internal record Inventory(string Root, List<Project> Items,int Skipped,int Files,DateTime Scanned,bool All=false);
internal static class Disk
{
    public const string VaultName=".ProjectVault-Archive";
    const FileAttributes Skip = FileAttributes.ReparsePoint | FileAttributes.System | FileAttributes.Offline | (FileAttributes)0x440000;
    public static bool Plain(FileSystemInfo f) => (f.Attributes & Skip)==0;
    public static void Guard(string path,bool file=false)
    {
        if(file && !Plain(new FileInfo(path)))throw new IOException("文件不可用或为链接。");
        for(var d = new DirectoryInfo(file?Path.GetDirectoryName(path)!:path); d!=null; d=d.Parent)
            if(!d.Exists || (d.Attributes & (FileAttributes.ReparsePoint|FileAttributes.Offline))!=0)
                throw new IOException("路径不存在、离线或包含目录链接。");
    }
    public static void RootOK(string dir)
    {
        if(CodexCatalog.Protected(dir))throw new IOException("Codex 数据目录只读，请使用 Codex 空间查看。");
        var drive=new DriveInfo(Path.GetPathRoot(dir)!);
        if(drive.DriveType!=DriveType.Fixed || !drive.DriveFormat.Equals("NTFS",StringComparison.OrdinalIgnoreCase))
            throw new IOException("请选择本机 NTFS 磁盘上的项目文件夹。");
        if(Path.TrimEndingDirectorySeparator(dir)==Path.GetPathRoot(dir) || dir.Split('\\').Contains(VaultName,StringComparer.OrdinalIgnoreCase))
            throw new IOException("请选择具体的项目目录或其父文件夹，不能选择盘符或恢复库。");
        foreach(var p in new[]{Environment.SpecialFolder.Windows,Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86,Environment.SpecialFolder.CommonApplicationData})
        {
            string prefix=Environment.GetFolderPath(p);
            if(prefix.Length>0 && (dir+"\\").StartsWith(prefix+"\\",StringComparison.OrdinalIgnoreCase)) throw new IOException("不支持系统或程序安装目录。");
        }
        Guard(dir);
    }
    [StructLayout(LayoutKind.Sequential)]
    struct FileData { public uint Attr,CLow,CHigh,ALow,AHigh,WLow,WHigh,Vol,High,Low,Links,IdH,IdL; }
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool GetFileInformationByHandle(SafeFileHandle h,out FileData data);
    [StructLayout(LayoutKind.Sequential)]
    struct BasicData { public long Created,Accessed,Written,Changed; public uint Attributes; }
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool GetFileInformationByHandleEx(SafeFileHandle h,int info,out BasicData data,uint length);
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct StreamData {
        public long Size;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=296)] public string Name;
    }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern IntPtr FindFirstStreamW(string path,int level,out StreamData info,uint flags);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool FindNextStreamW(IntPtr search,out StreamData info);
    [DllImport("kernel32.dll")] static extern bool FindClose(IntPtr search);
    // Native file APIs cannot rely on the app host having a longPathAware manifest.
    // Only expand canonical, local drive paths obtained from the NTFS scan.
    internal static string NativePath(string path){
        if(path.Length<248)return path;
        if(!char.IsAsciiLetter(path[0])||path[1]!=':'||path[2]!='\\'||Path.GetFullPath(path)!=path)
            throw new IOException("无法验证本地长路径。");
        return @"\\?\"+path;
    }
    public static bool SingleStream(string path){
        var h=FindFirstStreamW(NativePath(path),0,out var info,0);
        if(h==new IntPtr(-1))return false;
        try{return info.Name=="::$DATA" && !FindNextStreamW(h,out _) && Marshal.GetLastWin32Error()==38;}
        finally{FindClose(h);}
    }
    public static string FileKey(SafeFileHandle h)
    {
        if(!GetFileInformationByHandle(h,out var d)||d.Links!=1||
          ((FileAttributes)d.Attr & (Skip|FileAttributes.Hidden|FileAttributes.Encrypted|FileAttributes.ReadOnly|FileAttributes.SparseFile|FileAttributes.Compressed))!=0)
            throw new IOException("文件受保护或存在共享链接。");
        if(!GetFileInformationByHandleEx(h,0,out var basic,(uint)Marshal.SizeOf<BasicData>()))
            throw new IOException("无法校验文件更改时间。");
        return $"{d.Vol:x8}{d.IdH:x8}{d.IdL:x8}:{d.WHigh:x8}{d.WLow:x8}:{d.High:x8}{d.Low:x8}:{basic.Changed:x16}";
    }


    // Generated caches only. Never mark whole directories for removal.
    public static string? Classify(string root,string kind,string full,out bool extended)
    {
        extended=false;
        string rel=Path.GetRelativePath(root,full).ToLowerInvariant();
        var p=rel.Split('\\');
        if(p.Length<2 || p.Contains(".."))return null;
        string n=p[^1];
        if(full.ToLowerInvariant().Split('\\').Any(s=>s is ".git" or "node_modules" or "venv" or ".venv" or "site-packages" or "vendor" or "plugins" or "saved" or "backups" or ".projectvault-archive" or ".codex"))return null;
        if(p[^2]=="__pycache__" && Regex.IsMatch(n,@"^[\w.-]+\.cpython-\d{2,4}(?:\.opt-[12])?\.pyc$"))
        {
            string py=n[..n.LastIndexOf(".cpython-",StringComparison.Ordinal)]+".py";
            if(File.Exists(Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(full))!,py)))return "Python 字节码";
        }
        if(kind is ".NET" or "C++" or "Unreal Engine")
        {
            if(p[0]==".vs" && p.Contains("ipch") && n.EndsWith(".ipch"))return "VS 预编译缓存";
            if(p[0]==".vs" && p.Contains("filecontentindex") && n.EndsWith(".vsidx"))return "VS 索引";
        }
        if(kind=="Unreal Engine"&&p[0]=="deriveddatacache" && Regex.IsMatch(n,@"^[a-f0-9_-]{16,}\.udd$"))return "UE 派生缓存";
        if(kind=="Godot" && p.Length==3 && p[0]==".godot"&&p[1]=="imported" && Regex.IsMatch(n,@"^.+-[0-9a-f]{32}\.(ctex|stex|res|md5|sample)$"))return "Godot 导入缓存";
        if(kind==".NET" && p[0]=="obj" && (n=="project.nuget.cache" || n.EndsWith(".assets.cache") || n.EndsWith(".csproj.corecompileinputs.cache")||n.EndsWith(".csproj.assemblyreference.cache")))return ".NET 构建缓存";
        if(kind=="Node.js" && p.Length==3 && p[0]==".next" && p[1]=="cache" && n==".tsbuildinfo")return "Next.js 索引";
        extended=true;
        if(kind=="Node.js" && p.Length==5 && p[0]==".next" && p[1]=="cache" && p[2]=="webpack" &&
            Regex.IsMatch(n,@"^(index|\d+)\.pack(\.gz|\.br)?$"))return "Next.js 打包缓存";
        if(kind==".NET" && p[0]=="obj" && p.Length==2 && n=="project.assets.json")return ".NET 依赖索引";
        if(kind=="Rust" && p.Length==6 && p[0]=="target" && p[1] is "debug" or "release" &&
           p[2]=="incremental" && p[4].StartsWith("s-") && n is "dep-graph.bin" or "query-cache.bin" or "work-products.bin")
            return "Rust 增量编译缓存";
        if(kind=="Unity" && p.Length>=4 && p[0]=="library" && p[1]=="shadercache" &&
           Regex.IsMatch(n,@"^[0-9a-f]{16,64}\.bin$"))return "Unity 着色器缓存";
        if(p.Length==4 && p[0]==".pytest_cache" && p[1]=="v" && p[2]=="cache" &&
           n is "nodeids" or "lastfailed" or "stepwise")return "pytest 测试缓存";
        if(p.Length>=3 && p[0]==".mypy_cache" && Regex.IsMatch(p[1],@"^\d+\.\d+$") &&
           (n.EndsWith(".data.json")||n.EndsWith(".meta.json")))return "mypy 类型缓存";
        if(p.Length==3 && p[0]==".ruff_cache" && Regex.IsMatch(p[1],@"^\d+\.\d+\.\d+$") && Regex.IsMatch(n,@"^\d+$"))
            return "Ruff 检查缓存";
        return null;
    }
    public static bool CacheStillMatches(Candidate c){
        if(Classify(c.Origin,c.OriginKind,c.Path,out _)!=c.Category)return false;
        return c.Category switch{
            ".NET 构建缓存" or ".NET 依赖索引" or "UE 派生缓存" or "VS 预编译缓存" or "VS 索引" or "Unity 着色器缓存"
                =>Recognition.Types(new DirectoryInfo(c.Origin).EnumerateFileSystemInfos().Where(Plain).Select(f=>f.Name).ToArray()).Contains(c.OriginKind),
            "Next.js 索引" or "Next.js 打包缓存"=>File.Exists(Path.Combine(c.Origin,"package.json")),
            "Rust 增量编译缓存"=>File.Exists(Path.Combine(c.Origin,"Cargo.toml")),
            "Godot 导入缓存"=>File.Exists(Path.Combine(c.Origin,"project.godot")),
            _=>true
        };
    }
    public static Inventory Scan(string root,CancellationToken token, Action<int>? progress=null,IReadOnlySet<string>? separateRoots=null)
    {
        RootOK(root);
        var now=DateTime.UtcNow;
        var movieKeys=new Dictionary<string,string?>(StringComparer.OrdinalIgnoreCase);
        List<Project> items=[];
        int skip=0,files=0;
        void Walk(DirectoryInfo dir,Project? parent,int depth,Module? module=null,string? boundary=null)
        {
            token.ThrowIfCancellationRequested();
            if(depth>100){skip++;return;}
            FileSystemInfo[] entries;
            try {if(!Plain(dir)){skip++;return;}entries=dir.GetFileSystemInfos();}
            catch(Exception e) when(e is IOException or UnauthorizedAccessException){skip++;return;}
            boundary??=Recognition.Boundary(dir.FullName);
            var types=boundary==null?Recognition.Types(entries.Where(e=>Plain(e)).Select(e=>e.Name).ToArray()):[];
            var marker=types.FirstOrDefault();
            if(marker!=null)module=new(dir.FullName,types);
            var current=parent;
            if(current is null || (depth==1&&parent!.Kind=="文件夹"&&boundary==null) || (depth<=5 && marker!=null && parent!.Kind=="文件夹"))
            {
                current=new Project(dir.FullName,marker??"文件夹");
                items.Add(current);
            }
            current.Types.UnionWith(types);
            foreach(var e in entries)
            {
                token.ThrowIfCancellationRequested();
                FileInfo? counted=null;
                string? keep=boundary;
                try
                {
                    if(!Plain(e)){skip++;continue;}
                    if(e is DirectoryInfo sub)
                    {
                        if(separateRoots?.Contains(sub.FullName)==true)continue;
                        if(sub.Name.Equals(VaultName,StringComparison.OrdinalIgnoreCase)||sub.Name.Equals(".git",StringComparison.OrdinalIgnoreCase)||CodexCatalog.Protected(sub.FullName)){skip++;continue;}
                        Walk(sub,current,depth+1,module,boundary);
                        continue;
                    }
                    var f=(FileInfo)e;
                    current.Bytes+=f.Length;current.Files++;files++;
                    counted=f;
                    if(files%2000==0)progress?.Invoke(files);
                    if(f.LastWriteTimeUtc>current.Last)current.Last=f.LastWriteTimeUtc;
                    if(f.Extension.ToLowerInvariant() is ".zip" or ".7z" or ".rar")current.Packs+=f.Length;
                    if(boundary!=null||f.Length<=0)continue;
                    if(f.LastWriteTimeUtc>now.AddHours(-1)){keep="最近写入";continue;}
                    string origin=module?.Root??current.Path,kind=module?.Types[0]??current.Kind;
                    var cat=Classify(origin,kind,f.FullName,out bool extended);
                    if(cat==null&&module?.Types.Length>1){
                        foreach(var other in module.Types.Skip(1)){
                            cat=Classify(origin,other,f.FullName,out extended);
                            if(cat!=null){kind=other;break;}
                        }
                    }
                    bool extra=extended||f.LastWriteTimeUtc>now.AddHours(-24);
                    var artifact=cat==null?Artifact.Identify(f,now,movieKeys):null;
                    cat??=artifact?.Category;
                    if(cat==null)continue;
                    if(!SingleStream(f.FullName)){keep="访问受限";continue;}
                    using var h=File.OpenHandle(f.FullName,FileMode.Open,FileAccess.Read,FileShare.Read);
                    (artifact!=null?current.Artifacts:extra?current.Additional:current.Candidates).Add(new(f.FullName,f.Length,f.LastWriteTimeUtc.Ticks,cat,FileKey(h),origin,kind,artifact));
                    counted=null;
                }
                catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){skip++;keep="访问受限";}
                finally{
                    if(counted!=null)current.Group(Recognition.Keep(counted,keep)).Add(counted.Length,counted.FullName);
                }
            }
        }
        Walk(new DirectoryInfo(root),null,0);
        foreach(var project in items)Artifact.PlanRetention(project.Artifacts,now,token);
        return new(root,items.Where(p=>p.Files>0).OrderByDescending(p=>p.Bytes).ToList(),skip,files,DateTime.Now);
    }
}
