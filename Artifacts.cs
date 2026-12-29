using System.Buffers.Binary;
using System.Text.RegularExpressions;

namespace ProjectVault;

// Both higher levels can remove intermediates. Logs are opt-in for Purge only.
internal record Artifact(string Category,string? Option=null,string? Evidence=null)
{
    public const string Frames="渲染中间产物", Logs="旧诊断日志";
    static bool Marker(string path){
        var file=new FileInfo(path);
        if(!file.Exists||file.Length==0||!Disk.Plain(file))return false;
        Disk.Guard(path,true);
        return true;
    }
    static string? MovieKey(string path,DateTime frameTime)
    {
        if(!Marker(path)||File.GetLastWriteTimeUtc(path)<frameTime)return null;
        using var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,4096,FileOptions.RandomAccess);
        if(file.Length<65536)return null;
        var key=Disk.FileKey(file.SafeFileHandle);
        // Check top-level MP4 boxes. This does not establish artistic completeness or playability.
        Span<byte> header=stackalloc byte[8];
        bool media=false,index=false;
        for(int i=0;i<1024&&file.Position<file.Length;i++){
            var start=file.Position;
            file.ReadExactly(header);
            long size=BinaryPrimitives.ReadUInt32BigEndian(header);
            if(size<8||size>file.Length-start)return null;
            var tag=header[4..];
            if(i==0&&!tag.SequenceEqual("ftyp"u8))return null;
            if(tag.SequenceEqual("moov"u8)&&size>64)index=true;
            if(tag.SequenceEqual("mdat"u8)&&size>32768)media=true;
            file.Position=start+size;
        }
        return media&&index&&file.Position==file.Length?key:null;
    }
    static string SegmentPath(Candidate c){
        var folder=new FileInfo(c.Path).Directory!.Parent!.Name;
        if(!int.TryParse(folder,out int number))throw new IOException("分段编号无效。");
        return Path.Combine(c.Artifact!.Option!,"video_parts",$"seg_{number:D2}.mp4");
    }
    // Keep a stable sample by frame number. A second scan must not thin it out again.
    public static void PlanRetention(List<Candidate> artifacts,DateTime now,CancellationToken cancel){
        foreach(var c in artifacts)c.KeepInDeep=c.Category==Frames||c.Stamp>now.AddDays(-1).Ticks;
        var frames=artifacts.Where(c=>c.Category==Frames&&c.Path.EndsWith(".png",StringComparison.OrdinalIgnoreCase));
        foreach(var group in frames.GroupBy(c=>Path.GetDirectoryName(c.Path),StringComparer.OrdinalIgnoreCase)){
            cancel.ThrowIfCancellationRequested();
            static int Number(Candidate c)=>int.Parse(Path.GetFileNameWithoutExtension(c.Path));
            var ordered=group.OrderBy(Number).ToArray();
            if(ordered.Length<=2)continue;
            try{
                var segment=SegmentPath(ordered[0]);
                var key=MovieKey(segment,new DateTime(ordered.Max(c=>c.Stamp),DateTimeKind.Utc));
                if(key==null)continue;
                for(int i=1;i<ordered.Length-1;i++){
                    var c=ordered[i];
                    if(Number(c)%10==0||c.Stamp>now.AddDays(-1).Ticks)continue;
                    c.SegmentKey=key;
                    c.KeepInDeep=false;
                }
            }catch(Exception e)when(e is IOException or UnauthorizedAccessException){ /* Keep the whole set. */ }
        }
    }
    public static FileStream HoldSegment(Candidate c){
        string path=SegmentPath(c);
        Disk.Guard(path,true);
        var stream=File.OpenRead(path);
        try{
            if(c.SegmentKey==null||Disk.FileKey(stream.SafeFileHandle)!=c.SegmentKey)
                throw new IOException("对应的视频分段已变化，保留原帧。");
            return stream;
        }catch{stream.Dispose();throw;}
    }
    public static Artifact? Identify(FileInfo f,DateTime now,Dictionary<string,string?>? movieKeys=null){
        if(f.LastWriteTimeUtc>now.AddHours(-1)||Recognition.Boundary(f.FullName)!=null)return null;
        var ext=f.Extension.ToLowerInvariant();
        if(ext is ".tmp" or ".class" or ".py" or ".o" or ".aux" or ".fls" or ".fdb_latexmk" or ".tsbuildinfo"||f.Name.Contains(".tmp.",StringComparison.OrdinalIgnoreCase)){
            var hit=Recognition.Generated(f);
            if(hit!=null)return hit;
        }
        if(ext is not (".png" or ".mp4" or ".cache" or ".dll" or ".pdb" or ".o" or ".obj" or ".log" or ".txt"))return null;
        string path=f.FullName.ToLowerInvariant(),n=f.Name.ToLowerInvariant();
        var parts=path.Split('\\');
        if(parts.Any(s=>s is ".git" or ".codex" or ".projectvault-archive" or "outputs" or "deliverables" or "dist" or "archive" or "archives"
            or "backup" or "backups" or "project-archive" or "node_modules" or "plugins" or "venv" or ".venv" or "vendor" or "site-packages"
            or "savegames" or "autosaves" or "assets" or "content" or "references" or "export" or "exports" or "release-evidence"))return null;
        if(parts.Length<4)return null;
        var dir=f.Directory!;
        if(ext==".cache"&&parts.Length>=6&&parts[^4]=="shader_cache"&&
            Regex.IsMatch(parts[^3],@"^[a-z0-9_]+shader(rd|gles3)$")&&Regex.IsMatch(parts[^2],@"^[a-f0-9]{64}$")&&
            Regex.IsMatch(n,@"^[a-f0-9]{40}(\.d3d12|\.vulkan)?\.cache$")&&
            (parts[^5]==".godot"||parts[^6]=="roaming"))return new("Godot 着色器编译文件");
        if(ext is ".dll" or ".pdb" or ".txt" && parts.Length>=5 && parts[^4]=="obj" &&
            parts[^3] is "debug" or "release" && Regex.IsMatch(parts[^2],@"^net(?:coreapp|standard)?[0-9.]+(?:-windows[0-9.]*)?$")){
            var project=dir.Parent!.Parent!.Parent!;
            string name=ext==".txt"?Regex.Replace(n,@"\.csproj\.filelistabsolute\.txt$",""):Path.GetFileNameWithoutExtension(n);
            if(ext==".txt"&&name==n)return null;
            if(!Marker(Path.Combine(project.FullName,name+".csproj")))return null;
            if(ext==".txt")return new(".NET 编译清单");
            // Only remove intermediate copies that have a matching binary in the output folder.
            var output=Path.Combine(project.FullName,"bin",parts[^3],parts[^2],n);
            if(!Marker(output)||new FileInfo(output).Length!=f.Length)return null;
            using var a=File.OpenRead(output);using var b=File.OpenRead(f.FullName);
            if(!System.Security.Cryptography.SHA256.HashData(a).AsSpan().SequenceEqual(System.Security.Cryptography.SHA256.HashData(b)))return null;
            return new(".NET 重复编译文件",null,Disk.FileKey(a.SafeFileHandle));
        }
        if(ext is ".o" or ".obj" && Regex.IsMatch(n,@"\.(c|cc|cpp|cxx)\.(o|obj)$")){
            var cmake=dir;
            while(cmake!=null&&!cmake.Name.Equals("CMakeFiles",StringComparison.OrdinalIgnoreCase))cmake=cmake.Parent;
            if(cmake?.Parent?.Parent is DirectoryInfo source&&cmake.Parent.Name.Equals("build",StringComparison.OrdinalIgnoreCase)&&
               Marker(Path.Combine(cmake.Parent.FullName,"CMakeCache.txt"))&&Marker(Path.Combine(cmake.Parent.FullName,"build.ninja"))&&
               Marker(Path.Combine(source.FullName,"CMakeLists.txt"))){
                string[] rel=Path.GetRelativePath(cmake.FullName,f.FullName).Split('\\');
                if(rel.Length>=2&&rel[0].EndsWith(".dir",StringComparison.OrdinalIgnoreCase)){
                    var code=Path.Combine(source.FullName,Path.Combine(rel[1..]))[..^ext.Length];
                    if(Marker(code))return new("CMake 编译中间文件");
                }
            }
        }
        if(ext==".log"&&f.LastWriteTimeUtc<=now.AddDays(-7)){
            if((parts[^2]=="logs"&&parts[^3]=="saved"&&Regex.IsMatch(n,@"^.+-backup-\d{4}\.\d\d\.\d\d-\d\d\.\d\d\.\d\d\.log$"))||
                (parts.Length>=5&&parts[^4]==".local"&&parts[^3]=="sessions"&&n=="game.log")||
                (parts[^3]=="tmp"&&Regex.IsMatch(parts[^2],@"^(install|revision\d+)$")&&Regex.IsMatch(n,@"^([\w-]+-)?(un)?install_[\w.-]+_justforme\.log$")))
                return new(Logs,dir.Parent!.FullName);
        }
        bool frame=ext==".png"&&parts.Length>=7&&parts[^6]=="clips"&&parts[^4]=="segs"&&parts[^2]=="frames"&&
           Regex.IsMatch(parts[^3],@"^[0-9]+$")&&Regex.IsMatch(n,@"^[0-9]{4,8}\.png$");
        bool part=ext==".mp4"&&parts.Length>=5&&parts[^4]=="clips"&&parts[^2]=="video_parts"&&
            Regex.IsMatch(n,@"^seg_[0-9]{1,6}\.mp4$")&&Marker(Path.Combine(dir.FullName,"final.ffconcat"));
        if(frame||part){
            var clip=frame?dir.Parent!.Parent!.Parent!:dir.Parent!;
            var segment=frame?dir.Parent!:new DirectoryInfo(Path.Combine(clip.FullName,"segs",int.Parse(n[4..^4]).ToString()));
            if(!Marker(Path.Combine(segment.FullName,"bake.json"))||!Marker(Path.Combine(clip.FullName,"plan.json"))||
               !Marker(Path.Combine(clip.FullName,"story.py"))||!Marker(Path.Combine(clip.Parent!.Parent!.FullName,"run.py")))return null;
            var movie=Path.Combine(clip.FullName,"final.mp4");
            if(File.GetLastWriteTimeUtc(movie)<f.LastWriteTimeUtc)return null;
            // Share the header check for a scan only. Deletion always re-opens the movie.
            if(movieKeys==null||!movieKeys.TryGetValue(movie,out var key)){
                key=MovieKey(movie,f.LastWriteTimeUtc);
                if(movieKeys!=null)movieKeys[movie]=key;
            }
            if(key!=null)return new(Frames,clip.FullName,key);
        }
        return null;
    }
}
