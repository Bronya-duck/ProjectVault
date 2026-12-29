using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ProjectVault;

// Local Windows metadata adapter. No message bodies, credentials, CLI, or network calls.
internal sealed class ReadOnlyDb : IDisposable
{
    const string Dll="winsqlite3.dll";
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_open_v2([MarshalAs(UnmanagedType.LPUTF8Str)] string file,out IntPtr db,int flags,IntPtr vfs);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_busy_timeout(IntPtr db,int ms);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_close(IntPtr db);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_prepare_v2(IntPtr db,[MarshalAs(UnmanagedType.LPUTF8Str)] string sql,int n,out IntPtr stmt,IntPtr tail);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_step(IntPtr stmt);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_column_count(IntPtr stmt);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr sqlite3_column_text(IntPtr stmt,int col);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_finalize(IntPtr stmt);
    IntPtr handle;
    internal ReadOnlyDb(string file)
    {
        if(sqlite3_open_v2(file,out handle,1,IntPtr.Zero)!=0){Dispose();throw new IOException("无法打开只读索引。");}
        sqlite3_busy_timeout(handle,400);
    }
    public List<string[]> Read(string sql)
    {
        if(sqlite3_prepare_v2(handle,sql,-1,out var stmt,IntPtr.Zero)!=0)throw new IOException("索引结构不兼容。");
        try{
            List<string[]> rows=[];
            int n=sqlite3_column_count(stmt),rc;
            while((rc=sqlite3_step(stmt))==100){
                string[] row=new string[n];
                for(int i=0;i<n;i++)row[i]=Marshal.PtrToStringUTF8(sqlite3_column_text(stmt,i))??"";
                rows.Add(row);
            }
            if(rc!=101)throw new IOException("索引正忙，请刷新重试。");
            return rows;
        }finally{sqlite3_finalize(stmt);}
    }
    public void Dispose(){if(handle!=IntPtr.Zero){sqlite3_close(handle);handle=IntPtr.Zero;}}
}
internal record CodexThread(string Id,string Title,string Cwd,long Updated,bool Archived,bool Agent,string Parent,string Evidence,long? LogBytes,long Images);
internal class CodexGroup(string path,string name,bool registered,string projectId)
{
    public string Path {get;}=path;
    public string Name {get;}=name;
    public bool Registered {get;}=registered;
    public string ProjectId {get;}=projectId;
    public bool CanScan {get;}=CodexCatalog.Scannable(path);
    public List<CodexThread> Threads {get;}=[];
}
internal record CodexCatalog(string Status,string Source,List<CodexGroup> Groups,long Shared,long UnassignedImages)
{
    static readonly StringComparer IC=StringComparer.OrdinalIgnoreCase;
    public static string Home => Environment.GetEnvironmentVariable("CODEX_HOME") is string s && !string.IsNullOrWhiteSpace(s)
        ? s : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex");
    public static string Normalize(string? raw)
    {
        if(string.IsNullOrWhiteSpace(raw))return "";
        var s=raw.Replace('/','\\');
        if(s.StartsWith(@"\\?\",StringComparison.Ordinal))s=s[4..];
        if(!Regex.IsMatch(s,@"^[A-Za-z]:\\") || s.AsSpan(2).Contains(':'))return "";
        try{return Path.TrimEndingDirectorySeparator(Path.GetFullPath(s));}catch{return "";}
    }
    static bool In(string path,string dir)=>dir!=""&&(IC.Equals(path,dir)||path.StartsWith(dir+"\\",StringComparison.OrdinalIgnoreCase));
    public static bool Protected(string path){
        var dir=Normalize(path);
        return dir.Split('\\').Contains(".codex",IC)||In(dir,Normalize(Home));
    }
    public static bool Scannable(string path)
    {
        if(path.Length<=3 || Protected(path) || IC.Equals(path,Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)))return false;
        try{Disk.RootOK(path);return true;}catch{return false;}
    }
    static string Short(string s)=>s.Length<=130?s:s[..130]+"…";
    static long Size(FileInfo f){try{return f.Exists&&Disk.Plain(f)?f.Length:0;}catch{return 0;}}
    static long ImageSize(DirectoryInfo d){
        try{return Disk.Plain(d)?d.EnumerateFiles().Sum(Size):0;}catch{return 0;}
    }
    static string[] Columns(ReadOnlyDb db,string table)=>db.Read("pragma table_info("+table+")").Select(r=>r[1]).ToArray();
    static List<string[]> Query(ReadOnlyDb db,List<CodexGroup> groups)
    {
        var cols=Columns(db,"threads");
        if(!cols.Contains("id")||!cols.Contains("cwd"))throw new IOException();
        string Field(string col)=>cols.Contains(col)?col:"''";
        var tables=db.Read("select name from sqlite_master where type='table'").Select(x=>x[0]).ToHashSet();
        if(tables.Contains("projects")&&tables.Contains("project_roots"))
        {
            foreach(var r in db.Read("select p.id,p.name,r.path from projects p join project_roots r on r.project_id=p.id order by r.position")){
                var path=Normalize(r[2]);
                if(path!=""&&!groups.Any(g=>IC.Equals(g.Path,path)))groups.Add(new(path,Short(r[1].Length>0?r[1]:Path.GetFileName(path)),true,r[0]));
            }
        }
        var parents=new Dictionary<string,string>(IC);
        if(tables.Contains("thread_spawn_edges"))
            foreach(var e in db.Read("select child_thread_id,parent_thread_id from thread_spawn_edges"))parents[e[0]]=e[1];
        var sql=$"select id,substr(coalesce(nullif({Field("name")},''),{Field("title")}),1,130),cwd,{Field("updated_at")},{Field("archived")},case when {Field("source")} like '%subagent%' then 1 else 0 end,{Field("project_id")},{Field("rollout_path")},{Field("attached_thread_parent_id")} from threads";
        var rows=db.Read(sql);
        foreach(var r in rows)if(parents.TryGetValue(r[0],out var id)){r[8]=id;r[5]="1";}
        return rows;
    }

    static List<string[]> Fallback(string home)
    {
        var path=Path.Combine(home,"session_index.jsonl");var rows=new Dictionary<string,string[]>(IC);
        if(!File.Exists(path))return [];
        Disk.Guard(path,true);
        using var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
        using var reader=new StreamReader(file);
        while(reader.ReadLine() is string line){
            try{
                using var doc=JsonDocument.Parse(line);
                string Get(string key)=>doc.RootElement.TryGetProperty(key,out var v)?v.ToString():"";
                var id=Get("id");if(!Guid.TryParse(id,out _))continue;
                long updated=DateTimeOffset.TryParse(Get("updated_at"),out var date)?date.ToUnixTimeSeconds():0;
                rows[id]=[id,Short(Get("thread_name")),Get("cwd"),updated.ToString(),"0","0","","",""];
            }catch(JsonException){}catch(InvalidOperationException){}
        }
        return rows.Values.ToList();
    }
    public static CodexCatalog Discover(string? customHome=null)
    {
        var path=Normalize(customHome??Home);List<CodexGroup> groups=[];
        if(path.Length<=3 || !Directory.Exists(path))return new("未发现本机 Codex 数据目录。","",[],0,0);
        try{
            Disk.Guard(path);
            var home=new DirectoryInfo(path);
            var files=home.GetFiles().Where(Disk.Plain).ToArray();
            long shared=files.Where(f=>Regex.IsMatch(f.Name,@"^(state|thread_history)_\d+\.sqlite(-wal|-shm)?$")).Sum(Size);
            List<string[]>? rows=null;string source="";
            var state=files.Where(f=>Regex.IsMatch(f.Name,@"^state_\d+\.sqlite$")).OrderByDescending(f=>int.TryParse(f.Name[6..^7],out var ver)?ver:0).FirstOrDefault();
            if(state!=null){
                try{using var db=new ReadOnlyDb(state.FullName);rows=Query(db,groups);source=state.Name;}
                catch(Exception ex) when(ex is IOException or DllNotFoundException or EntryPointNotFoundException){groups.Clear();}
            }
            string note="";
            if(rows==null){
                rows=Fallback(path);source="session_index.jsonl";
                note=rows.Count==0?"未找到可读的 Codex 索引，请稍后刷新。":"仅找到备用索引，部分工作目录、归档状态和子代理关系不可用。";
            }
            var images=new Dictionary<string,long>(IC);
            var imageDir=new DirectoryInfo(Path.Combine(path,"generated_images"));
            if(imageDir.Exists&&Disk.Plain(imageDir))
                foreach(var d in imageDir.EnumerateDirectories())if(Guid.TryParseExact(d.Name,"D",out _))images[d.Name]=ImageSize(d);
            var byPath=groups.ToDictionary(g=>g.Path,IC);
            var roots=groups.OrderByDescending(g=>g.Path.Length).ToList();
            var owner=new Dictionary<string,CodexGroup>(IC);
            var usedPaths=new HashSet<string>(IC);
            var byId=rows.DistinctBy(r=>r[0],IC).ToDictionary(r=>r[0],IC);
            CodexGroup Match(string[] r,HashSet<string> seen,out string evidence){
                string cwd=Normalize(r[2]);
                var g=roots.FirstOrDefault(p=>p.ProjectId==r[6]&&In(cwd,p.Path))??roots.FirstOrDefault(p=>p.ProjectId==r[6]);
                evidence="项目 ID";
                if(g==null && r[5]=="1" && seen.Count<16 && seen.Add(r[0]) && byId.TryGetValue(r[8],out var parent)){
                    g=owner.GetValueOrDefault(parent[0])??Match(parent,seen,out _);
                    if(g.Path=="")g=null;else evidence="父对话关系";
                }
                if(g==null){
                    g=roots.FirstOrDefault(p=>In(cwd,p.Path));
                    evidence=g==null?(cwd==""?"缺少可识别的本地目录":"独立工作目录"):IC.Equals(cwd,g.Path)?"项目根目录":"项目子目录";
                }
                if(g==null&&!byPath.TryGetValue(cwd,out g)){
                    g=new(cwd,cwd==""?"未匹配目录":Path.GetFileName(cwd),false,"");groups.Add(g);byPath[cwd]=g;
                }
                return g;
            }
            foreach(var r in byId.Values.OrderBy(row=>row[5])){
                var g=Match(r,new(IC),out string evidence);owner[r[0]]=g;
                long? bytes=null;string log=Normalize(r[7]);
                if((In(log,Path.Combine(path,"sessions"))||In(log,Path.Combine(path,"archived_sessions")))&&
                    log.EndsWith(".jsonl",StringComparison.OrdinalIgnoreCase)&&usedPaths.Add(log)){
                    try{var f=new FileInfo(log);if(f.Exists){Disk.Guard(log,true);bytes=f.Length;}}catch(IOException){}catch(UnauthorizedAccessException){}
                }
                long.TryParse(r[3],out var stamp);
                images.Remove(r[0],out long img);
                bool agent=r[5]=="1";
                g.Threads.Add(new(r[0],agent?"子代理任务":Short(string.IsNullOrWhiteSpace(r[1])?"未命名对话":r[1]),Normalize(r[2]),stamp,r[4]=="1",agent,r[8],evidence,bytes,img));
            }
            return new(note,source,groups,shared,images.Values.Sum());
        }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or ArgumentException){
            return new("本机索引暂不可用，请检查目录权限或稍后重试。","",[],0,0);
        }
    }
}
