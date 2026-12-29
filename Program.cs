using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using System.Reflection;
using System.Text.Json;

namespace ProjectVault;
internal static class Program
{
    [STAThread] static void Main()
    {
        ApplicationConfiguration.Initialize();
        using var singleton=new Mutex(true,@"Local\ProjectVault-08",out bool first);
        if(!first){MessageBox.Show("ProjectVault 已经在运行中。");return;}
        Application.Run(new Desktop());
    }
}
internal sealed class Desktop : Form
{
    static readonly string Home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ProjectVault");
    readonly Recovery recovery=new(Home);
    readonly WebView2 browser=new(){Dock=DockStyle.Fill,AllowExternalDrop=false};
    Inventory? current;
    CodexCatalog? catalog;
    int catalogRevision;
    CancellationTokenSource? scanning;
    bool busy;
    int revision;
    static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web);
    public Desktop(){
        Text="ProjectVault 1.0  ·  全部项目";
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        BackColor=Color.FromArgb(245,247,248); StartPosition=FormStartPosition.CenterScreen;
        var screen=Screen.PrimaryScreen!.WorkingArea;
        double scale=DeviceDpi/96d;
        MinimumSize=new Size(Math.Min(screen.Width,(int)(850*scale)),Math.Min(screen.Height,(int)(590*scale)));
        ClientSize=new Size(Math.Min((int)(screen.Width*.91),(int)(1360*scale)),Math.Min((int)(screen.Height*.88),(int)(880*scale)));
        Controls.Add(browser);
        Shown+=async(_,_)=>await Init();
        FormClosing+=(_,args)=>{if(busy){args.Cancel=true;scanning?.Cancel();Text="ProjectVault · 请等待当前任务结束后再退出";}};
    }
    static string Asset(string name)
    {
        using var reader=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("ProjectVault.ui."+name)!);
        return reader.ReadToEnd();
    }
    async Task Init(){
        try{
            var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(Home,"Browser"));
            await browser.EnsureCoreWebView2Async(env);
            var web=browser.CoreWebView2;
            web.Settings.AreDevToolsEnabled=false;
            web.Settings.AreDefaultContextMenusEnabled=false;
            web.Settings.AreHostObjectsAllowed=false;
            web.Settings.IsStatusBarEnabled=false;
            web.NewWindowRequested+=(_,a)=>a.Handled=true;
            bool initial=true;
            web.NavigationStarting+=(_,a)=>{
                a.Cancel=!initial||!(a.Uri=="about:blank"||a.Uri.StartsWith("data:text/html;",StringComparison.OrdinalIgnoreCase));
                initial=false;
            };
            web.WebMessageReceived+=async(_,a)=>{
                if(a.Source==web.Source && (a.Source=="about:blank"||a.Source.StartsWith("data:text/html;",StringComparison.OrdinalIgnoreCase)))
                    await Request(a.WebMessageAsJson);
            };
            web.NavigateToString(Asset("index.html").Replace("/*STYLE*/",Asset("app.css")+"\n"+Asset("codex.css")+"\n"+Asset("workspace.css")).Replace("/*SCRIPT*/",Asset("codex.js")+"\n"+Asset("workspace.js")+"\n"+Asset("app.js")));
        }catch(Exception e){
            MessageBox.Show("启动失败，请检查 Microsoft Edge WebView2 Runtime。\n"+e.Message,"ProjectVault");Close();
        }
    }
    void Send(object obj)
    {
        if(IsDisposed)return;
        if(InvokeRequired){BeginInvoke(new Action(()=>Send(obj)));return;}
        browser.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(obj,Json));
    }
    void Progress(string message)=>Send(new {type="busy",message});
    async Task Discover()
    {
        var found=await Task.Run(()=>CodexCatalog.Discover());
        catalog=found;
        Send(new{type="codex",catalog,version=++catalogRevision});
    }
    async Task ScanAll(string? message=null,List<BatchResult>? results=null)
    {
        Progress("正在识别全部 Codex 项目…");
        using var cts=new CancellationTokenSource();
        bool canCancel=message==null;
        scanning=canCancel?cts:null;
        try{
            await Discover();
            if(catalog==null||!catalog.Groups.Any(g=>g.Registered)){
                if(results!=null)Send(new{type="batch",results,message});
                else Send(new{type="note",message="未找到已登记的本机 Codex 项目，可手动选择其他目录。"});
                return;
            }
            var all=await Task.Run(()=>Workspace.Scan(catalog.Groups,cts.Token,s=>Progress((canCancel?"正在扫描":"正在更新")+s)));
            var history=recovery.History(Workspace.Roots(all));
            var asleep=history.Where(x=>x.SleepPath!=null&&!x.Restored&&x.Count>0&&x.Exists).Select(x=>x.SleepPath);
            current=all; revision++;
            Send(new {type="scan",scan=all,history,asleep,revision,message,results});
        }finally{scanning=null;}
    }
    async Task Scan(string root,string? message=null)
    {
        Progress("正在读取项目目录…");
        using var cts=new CancellationTokenSource();
        scanning=cts;
        try{
            await Discover();
            var registered=catalog!.Groups.Where(g=>g.Registered).Select(g=>g.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
            current=await Task.Run(()=>Disk.Scan(root,cts.Token,n=>Progress($"已统计 {n:N0} 个文件…"),registered.Contains(root)?registered:null));
            revision++;
            var drive=new DriveInfo(Path.GetPathRoot(root)!);
            var history=recovery.History(root);
            var asleep=history.Where(x=>x.SleepPath!=null&&!x.Restored&&x.Count>0&&x.Exists).Select(x=>x.SleepPath);
            Send(new {type="scan",scan=current,drive=drive.Name,capacity=drive.TotalSize,free=drive.AvailableFreeSpace,history,asleep,revision,message});
        }finally{scanning=null;}
    }
    async Task Request(string body)
    {
        using var doc=JsonDocument.Parse(body);
        var request=doc.RootElement;
        var action=request.GetProperty("action").GetString();
        if(action=="cancel"){scanning?.Cancel();return;}
        if(busy)return;
        busy=true;
        try{
            if(action=="scanAll"){await ScanAll();return;}
            if(action=="codex"){await Discover();return;}
            if(action=="scanCodex"){
                int index=request.GetProperty("index").GetInt32();
                if(catalog==null||request.GetProperty("version").GetInt32()!=catalogRevision||
                   index<0||index>=catalog.Groups.Count||!CodexCatalog.Scannable(catalog.Groups[index].Path))
                    throw new IOException("该项目目录当前不可扫描，请刷新 Codex 索引。");
                await Scan(catalog.Groups[index].Path);return;
            }
            if(action=="choose"){
                using var dialog=new FolderBrowserDialog{Description="选择一个项目或存放多个项目的文件夹",UseDescriptionForTitle=true,ShowNewFolderButton=false};
                if(dialog.ShowDialog(this)==DialogResult.OK)await Scan(dialog.SelectedPath);
                return;
            }
            if(current==null || request.GetProperty("revision").GetInt32()!=revision)throw new IOException("扫描结果已更新，请重新选择项目。");
            var scan=current;
            var level=request.TryGetProperty("level",out var mode)?mode.GetString() switch {
                "Standard"=>CleanupLevel.Standard,"Deep"=>CleanupLevel.Deep,"Purge"=>CleanupLevel.Purge,
                _=>throw new IOException("请选择有效的清理等级。")
            }:CleanupLevel.Standard;
            var options=level!=CleanupLevel.Standard && request.TryGetProperty("options",out var requested)
                ?requested.Deserialize<HashSet<string>>()??[]:new HashSet<string>();
            if(action=="rescan"){if(scan.All)await ScanAll();else await Scan(scan.Root);return;}
            if(action=="paths"){
                var project=scan.Items[request.GetProperty("id").GetInt32()];
                project=project.Expanded(level,options);
                var offset=Math.Max(0,request.GetProperty("offset").GetInt32());
                bool fromReview=request.TryGetProperty("fromReview",out var origin)&&origin.GetBoolean();
                Send(new {type="paths",offset,fromReview,id=request.GetProperty("id").GetInt32(),rows=project.Candidates.Skip(offset).Take(100).Select(x=>new{path=Path.GetRelativePath(project.Path,x.Path),x.Size,x.Category,reason=Recognition.Reason(x.Category),direct=level==CleanupLevel.Purge||x.Artifact!=null})});
                return;
            }
            if(action=="pack"){
                var ids=request.GetProperty("ids").Deserialize<List<int>>()!.Distinct().ToList();
                var sleep=request.GetProperty("sleep").GetBoolean();
                bool permanent=level==CleanupLevel.Purge;
                if(permanent&&(sleep||!request.TryGetProperty("confirmation",out var phrase)||phrase.GetString()!="彻底删除"))
                    throw new IOException("未确认彻底删除，操作已取消。");
                if(ids.Count==0||ids.Any(i=>i<0||i>=scan.Items.Count))throw new IOException("请重新选择项目。");
                if(options.Count>0&&(!request.TryGetProperty("acceptExtras",out var accept)||!accept.GetBoolean()||
                    !options.IsSubsetOf(ids.SelectMany(i=>scan.Items[i].Artifacts).Where(c=>permanent||c.Artifact!.Category!=Artifact.Logs).Select(c=>c.Artifact!.Option).OfType<string>())))
                    throw new IOException("额外文件尚未确认，请重新核对。");
                bool mixed=level==CleanupLevel.Deep&&ids.Any(i=>scan.Items[i].Expanded(level,options).Candidates.Any(c=>c.Artifact!=null));
                if(mixed&&(sleep||!request.TryGetProperty("acceptDirect",out var agree)||!agree.GetBoolean()))
                    throw new IOException("请确认中间产物将直接删除且不可恢复。");
                string title=permanent?"彻底删除":level==CleanupLevel.Deep?"深度清理":"标准清理";
                string preparing=permanent||mixed?"正在核对待删除文件…":"正在准备缓存恢复包…";
                if(scan.All){
                    Progress(preparing);
                    var outcomes=await Task.Run(()=>Workspace.Pack(scan,ids,sleep,recovery,Progress,level,options));
                    var msg=$"{title} · 共选择 {outcomes.Count} 个项目，已处理 {outcomes.Sum(r=>r.Files)} 个文件，其中直接删除 {outcomes.Sum(r=>r.Direct)} 个，按文件长度净节省 {Format(outcomes.Sum(r=>r.Saved))}。";
                    await ScanAll(msg,outcomes);
                    return;
                }
                Progress(preparing);
                var r=await Task.Run(()=>recovery.Execute(scan,ids,sleep,Progress,level,options));
                await Scan(scan.Root,$"{title} · 处理 {r.Count} 个文件，其中直接删除 {r.Direct} 个，跳过 {r.Skipped} 个。按文件长度净节省 {Format(r.Saved)}。{r.Warning}");
                return;
            }
            if(action=="restore"){
                var id=request.GetProperty("id").GetString();
                var r=recovery.History(Workspace.Roots(scan)).Single(x=>x.Id==id&&!x.Restored);
                Progress("准备恢复…");
                var (n,c)=await Task.Run(()=>recovery.Restore(r,Progress));
                var msg=$"恢复 {n} 个文件，冲突或缺失目录 {c} 个。已保留恢复包，不覆盖现有文件。";
                if(scan.All)await ScanAll(msg);else await Scan(scan.Root,msg);
            }
        }
        catch(OperationCanceledException){Send(new{type="note",message="已取消本次扫描。"});}
        catch(Exception e){Send(new{type="error",message=e.Message});}
        finally{busy=false;Text="ProjectVault 1.0  ·  全部项目";}
    }
    static string Format(long n)=>Math.Abs(n)>=1048576?$"{n/1048576.0:N2} MiB":$"{n/1024.0:N1} KiB";
}
