using System.Text.RegularExpressions;
using System.Security.Cryptography;

namespace ProjectVault;

internal record Module(string Root,string[] Types);
internal sealed class KeptGroup(string name,string reason)
{
    public string Name {get;}=name;
    public string Reason {get;}=reason;
    public int Count {get;private set;}
    public long Bytes {get;private set;}
    public string Example {get;private set;}="";
    long largest=-1;
    public void Add(long bytes,string path,int count=1,long? max=null){
        Bytes+=bytes; Count+=count;
        if((max??bytes)>largest){largest=max??bytes;Example=path;}
    }
    public void Merge(KeptGroup other)=>Add(other.Bytes,other.Example,other.Count,other.largest);
}

internal static class Recognition
{
    public static string[] Types(string[] names){
        List<string> types=[];
        var set=new HashSet<string>(names,StringComparer.OrdinalIgnoreCase);
        bool Has(params string[] names)=>names.Any(set.Contains);
        var ext=names.Select(Path.GetExtension).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if(ext.Contains(".uproject"))types.Add("Unreal Engine");
        if(Has("project.godot"))types.Add("Godot");
        if(Has("ProjectSettings")&&Has("Assets"))types.Add("Unity");
        if(Has("CMakeLists.txt")||ext.Contains(".vcxproj"))types.Add("C++");
        if(ext.Overlaps([".csproj",".sln",".slnx",".fsproj"]))types.Add(".NET");
        if(Has("pom.xml"))types.Add("Maven");
        if(Has("build.gradle","build.gradle.kts"))types.Add("Gradle");
        if(Has("Cargo.toml"))types.Add("Rust");
        if(Has("package.json"))types.Add("Node.js");
        if(Has("tsconfig.json"))types.Add("TypeScript");
        if(Has("go.mod"))types.Add("Go");
        if(Has("pubspec.yaml"))types.Add("Dart / Flutter");
        if(Has("pyproject.toml","setup.py","requirements.txt")||ext.Contains(".py"))types.Add("Python");
        if(ext.Contains(".tex"))types.Add("LaTeX");
        if(ext.Contains(".ipynb"))types.Add("Jupyter");
        if(ext.Overlaps([".blend",".aep",".prproj",".drp",".kdenlive"])||Has("clips")&&Has("run.py"))types.Add("视频 / 动画");
        if(ext.Overlaps([".safetensors",".onnx",".gguf"]))types.Add("机器学习");
        if(Has("benchmark-results")||ext.Overlaps([".npz",".parquet",".rproj"]))types.Add("数据分析");
        if(types.Count==0&&Has(".git"))types.Add("Git");
        return types.ToArray();
    }

    // These boundaries take precedence over every cleanup rule, including nested modules.
    public static string? Boundary(string path){
        foreach(string s in path.ToLowerInvariant().Split('\\')){
            switch(s){
                case ".git":case ".codex":case ".projectvault-archive":return "受保护目录";
                case "node_modules":case "vendor":case ".venv":case "venv":case "site-packages":case "plugins":case "third_party":case "thirdparty":return "依赖与环境";
                case "archive":case "archives":case "backups":case "backup":case "project-archive":case "autosaves":case "savegames":case "checkpoints":case ".ipynb_checkpoints":return "备份与存档";
                case "dist":case "outputs":case "deliverables":case "export":case "exports":case "release-evidence":case "publish":return "交付与发布";
                case "assets":case "content":case "references":case "raw":case "originals":case "素材":case "原始素材":return "原始素材";
                case "benchmark-results":case "datasets":case "dataset":case "weights":case "models":return "数据与模型";
            }
        }
        return null;
    }
    public static string Keep(FileInfo f,string? boundary){
        if(boundary!=null)return boundary;
        string ext=f.Extension.ToLowerInvariant();
        if(f.Name.StartsWith(".env",StringComparison.OrdinalIgnoreCase))return "源码与配置";
        return ext switch {
            ".py" or ".cs" or ".h" or ".hpp" or ".c" or ".cpp" or ".rs" or ".gd" or ".go" or ".js" or ".ts" or ".tsx" or ".jsx" or ".java" or ".kt" or ".swift" or ".dart" or ".html" or ".css" or ".vue" or ".tex" or ".ipynb" or ".sh" or ".ps1" or ".json" or ".ini" or ".toml" or ".xml" or ".yaml" or ".yml" or ".lock" or ".csproj" or ".sln" or ".uproject" or ".godot" or ".gradle" or ".kts"=>"源码与配置",
            ".zip" or ".rar" or ".7z" or ".gz" or ".tar" or ".iso" or ".bak" or ".sav"=>"备份与存档",
            ".sqlite" or ".sqlite3" or ".db" or ".parquet" or ".csv" or ".npz" or ".npy" or ".safetensors" or ".onnx" or ".gguf" or ".pt" or ".ckpt" or ".jsonl" or ".sql"=>"数据与模型",
            ".png" or ".jpg" or ".jpeg" or ".webp" or ".gif" or ".wav" or ".mp3" or ".mp4" or ".mov" or ".mkv" or ".blend" or ".psd" or ".aep" or ".fbx" or ".uasset" or ".unity" or ".tscn"=>"媒体与工程素材",
            ".exe" or ".dll" or ".pdb" or ".apk" or ".aab" or ".msi" or ".pck" or ".jar" or ".so" or ".dylib"=>"程序与运行文件",
            ".docx" or ".pdf" or ".pptx" or ".xlsx" or ".md" or ".odt"=>"文档与报告",
            ".tmp" or ".obj" or ".o" or ".pyc" or ".class" or ".cache" or ".log" or ".aux" or ".tsbuildinfo"=>"生成依据不足",
            _=>"用途未确认"
        };
    }
    static bool Exists(string path){
        var f=new FileInfo(path);
        if(!f.Exists||!Disk.Plain(f)||f.Length==0)return false;
        Disk.Guard(path,true);
        return true;
    }
    static bool Header(string file,ReadOnlySpan<byte> expected){
        using var stream=File.OpenRead(file);
        Span<byte> bytes=stackalloc byte[expected.Length];
        return stream.Read(bytes)==expected.Length&&bytes.SequenceEqual(expected);
    }
    static string? ProjectAt(FileInfo file,string folder){
        for(var d=file.Directory;d?.Parent!=null;d=d.Parent)
            if(d.Name.Equals(folder,StringComparison.OrdinalIgnoreCase))return d.Parent.FullName;
        return null;
    }
    public static Artifact? Generated(FileInfo f){
        string ext=f.Extension.ToLowerInvariant();
        // Only explicit temporary names alongside an identical final file qualify.
        if(ext==".tmp"||Path.GetFileNameWithoutExtension(f.Name).EndsWith(".tmp",StringComparison.OrdinalIgnoreCase)){
            string final=ext==".tmp"?f.FullName[..^4]:f.FullName[..^(ext.Length+4)]+ext;
            if(Path.GetFileName(final).Contains(".tmp.",StringComparison.OrdinalIgnoreCase))return null;
            if(Path.GetExtension(final).ToLowerInvariant() is ".pdf" or ".docx" or ".xlsx" or ".pptx" or ".png" or ".jpg" or ".mp4" or ".wav" or ".zip"){
                if(!Exists(final)||new FileInfo(final).Length!=f.Length||File.GetLastWriteTimeUtc(final)<f.LastWriteTimeUtc)return null;
                using var a=File.OpenRead(final);using var b=File.OpenRead(f.FullName);
                if(SHA256.HashData(a).AsSpan().SequenceEqual(SHA256.HashData(b)))return new("交付临时副本",null,Disk.FileKey(a.SafeFileHandle));
            }
            return null;
        }
        if(ext==".class"){
            if(!Header(f.FullName,[0xca,0xfe,0xba,0xbe]))return null;
            foreach(bool maven in new[]{true,false}){
                var root=ProjectAt(f,maven?"target":"build");
                if(root==null)continue;
                string rel=Path.GetRelativePath(root,f.FullName).Replace('\\','/');
                var m=Regex.Match(rel,maven?@"^target/(classes|test-classes)/(.+)\.class$":@"^build/classes/(?:java|kotlin)/(main|test)/(.+)\.class$",RegexOptions.IgnoreCase);
                if(!m.Success)continue;
                string area=m.Groups[1].Value.StartsWith("test",StringComparison.OrdinalIgnoreCase)?"test":"main";
                string name=m.Groups[2].Value.Split('$')[0];
                string? manifest=(maven?new[]{"pom.xml"}:new[]{"build.gradle","build.gradle.kts"}).FirstOrDefault(n=>Exists(Path.Combine(root,n)));
                if(manifest==null)continue;
                foreach(var lang in new[]{"java","kotlin"}){
                    var source=Path.Combine(root,"src",area,lang,name+(lang=="java"?".java":".kt"));
                    if(Exists(source))return new("JVM 编译中间文件",null,source);
                }
            }
        }
        if(ext==".py"&&ProjectAt(f,"build") is string py){
            var match=Regex.Match(Path.GetRelativePath(py,f.FullName).Replace('\\','/'),@"^build/lib(?:\.[\w.-]+)?/(.+\.py)$",RegexOptions.IgnoreCase);
            if(!match.Success||!(Exists(Path.Combine(py,"pyproject.toml"))||Exists(Path.Combine(py,"setup.py"))))return null;
            foreach(string from in new[]{py,Path.Combine(py,"src")}){
                string original=Path.GetFullPath(Path.Combine(from,match.Groups[1].Value));
                if(!Exists(original)||new FileInfo(original).Length!=f.Length||original.Equals(f.FullName,StringComparison.OrdinalIgnoreCase))continue;
                using var a=File.OpenRead(original);using var b=File.OpenRead(f.FullName);
                if(SHA256.HashData(a).AsSpan().SequenceEqual(SHA256.HashData(b)))return new("Python 构建副本",null,Disk.FileKey(a.SafeFileHandle));
            }
        }
        if(ext==".o"&&ProjectAt(f,"target") is string rust&&
           Regex.IsMatch(Path.GetRelativePath(rust,f.FullName).Replace('\\','/'),@"^target/(release|debug)/incremental/[\w-]+/s-[\w-]+/[\w-]+\.o$")&&
           Exists(Path.Combine(rust,"Cargo.toml"))&&Exists(Path.Combine(f.DirectoryName!,"dep-graph.bin"))&&
           (Exists(Path.Combine(rust,"src","main.rs"))||Exists(Path.Combine(rust,"src","lib.rs"))))
            return new("Rust 增量目标文件",null,rust);
        if(ext is ".aux" or ".fls" or ".fdb_latexmk"){
            var tex=Path.ChangeExtension(f.FullName,".tex");var pdf=Path.ChangeExtension(f.FullName,".pdf");
            if(!Exists(tex)||!Exists(pdf)||!Header(pdf,"%PDF-"u8)||File.GetLastWriteTimeUtc(pdf)<File.GetLastWriteTimeUtc(tex))return null;
            if(ext==".aux"?Header(f.FullName,@"\relax"u8):ext==".fls"?Header(f.FullName,"PWD "u8):Header(f.FullName,"# Fdb version"u8))
                return new("LaTeX 辅助文件",null,tex);
        }
        if(ext==".tsbuildinfo"&&f.Length<=16*1024*1024&&Exists(Path.Combine(f.DirectoryName!,"tsconfig.json"))){
            try{
                using var stream=File.OpenRead(f.FullName);
                using var doc=System.Text.Json.JsonDocument.Parse(stream);
                var top=doc.RootElement;
                if(top.ValueKind==System.Text.Json.JsonValueKind.Object&&top.TryGetProperty("version",out _)&&
                   top.TryGetProperty("fileNames",out var names)&&names.ValueKind==System.Text.Json.JsonValueKind.Array&&top.TryGetProperty("fileInfos",out _))
                    return new("TypeScript 构建索引");
            }catch(System.Text.Json.JsonException){}
        }
        return null;
    }
    public static string Reason(string name)=>name switch{
        "交付临时副本"=>"临时文件与同目录、同名的最终文件哈希一致，保留最终文件。",
        "源码与配置"=>"源文件、项目描述或配置可能包含手工修改。",
        "依赖与环境"=>"项目可能直接依赖这些文件，未假定能够重新安装。",
        "备份与存档"=>"可能是独立备份、历史快照或存档。",
        "交付与发布"=>"位于交付或发布目录，避免影响已发布的版本。",
        "数据与模型"=>"训练权重、数据库或实验结果不一定能重建。",
        "原始素材" or "媒体与工程素材"=>"素材、成片或缺少生成链证据的媒体，保留原件。",
        "文档与报告"=>"可能是可编辑原稿或最终报告。",
        "程序与运行文件"=>"未证实是可重建的编译副本，可能参与运行或调试。",
        "最近写入"=>"最后修改未满一小时，可能仍在使用。",
        "受保护目录"=>"目录有保留标记或属于受保护区域。",
        "访问受限"=>"文件有额外数据流、链接、访问限制或正在被占用。",
        "生成依据不足"=>"缺少必要的源码、工程标志、文件格式或输出证明。",
        "Python 字节码"=>"位于 __pycache__，且同名 Python 源文件存在。",
        "JVM 编译中间文件"=>"构建描述、编译目录、CLASS 文件头和对应源码均匹配。",
        "Python 构建副本"=>"build/lib 下的副本与源码 SHA-256 一致，保留源码。",
        "Rust 增量目标文件"=>"Cargo 工程的增量编译目录中存在对应的依赖图。",
        "LaTeX 辅助文件"=>"匹配 TeX 源文档和已导出的 PDF，文件头符合辅助格式。",
        "TypeScript 构建索引"=>"存在 tsconfig.json，文件内容符合增量编译索引。",
        "CMake 编译中间文件"=>"CMake、Ninja 构建文件和对应源文件均存在。",
        ".NET 重复编译文件"=>"obj 中的文件与 bin 同名输出哈希一致，保留 bin。",
        ".NET 编译清单"=>"编译清单位于 obj，且存在同名项目文件。",
        "Godot 着色器编译文件"=>"着色器目录及编译文件的哈希命名均匹配。",
        "渲染中间产物" or "渲染帧"=>"已核对分段描述、脚本和成片结构。逐帧修改可能需重新渲染。",
        "旧诊断日志"=>"匹配指定的诊断日志格式且至少 7 天未更新。",
        "用途未确认"=>"无法确定可以重新生成，默认保留。",
        _=>"符合该工具的生成目录和文件命名规则。"
    };
}
