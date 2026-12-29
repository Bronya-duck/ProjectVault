namespace ProjectVault;

// A row is one registered local root. Nested roots are scanned separately, never through their parent.
internal record BatchResult(string Name,string Path,int Files,int Skipped,long Saved,string? Problem,int Direct=0,string? Warning=null);
internal static class Workspace
{
    public static HashSet<string> Roots(Inventory scan) =>
        scan.All?scan.Items.Select(x=>x.Path).ToHashSet(StringComparer.OrdinalIgnoreCase):new(StringComparer.OrdinalIgnoreCase){scan.Root};

    public static Inventory Scan(IEnumerable<CodexGroup> groups,CancellationToken cancel,Action<string>? progress=null)
    {
        var unique=groups.Where(g=>g.Registered).DistinctBy(g=>g.Path,StringComparer.OrdinalIgnoreCase).ToArray();
        var roots=unique.Select(g=>g.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        List<Project> list=[];
        int skipped=0,files=0;
        foreach(var g in unique){
            cancel.ThrowIfCancellationRequested();
            string step=$"项目 {list.Count+1} / {unique.Length} · {g.Name}";
            progress?.Invoke(step);
            try{
                if(!g.CanScan||!CodexCatalog.Scannable(g.Path))throw new IOException("目录不存在、不受支持或已受保护");
                var one=Disk.Scan(g.Path,cancel,n=>progress?.Invoke($"{step}　{n:N0} 个文件"),roots);
                var items=one.Items;
                var kinds=items.SelectMany(p=>p.Types).Distinct().OrderBy(t=>t=="Git").ToArray();
                var aggregated=new Project(g.Path,kinds.Length>0?string.Join(" · ",kinds.Take(3)):"文件夹"){
                    DisplayName=g.Name,
                    Bytes=items.Sum(x=>x.Bytes),Packs=items.Sum(x=>x.Packs),Files=one.Files,
                    Last=items.Count==0?DateTime.MinValue:items.Max(x=>x.Last),
                    Problem=items.Count==0&&one.Skipped>0?"没有可读文件":null
                };
                aggregated.Candidates.AddRange(items.SelectMany(x=>x.Candidates));
                aggregated.Additional.AddRange(items.SelectMany(x=>x.Additional));
                aggregated.Artifacts.AddRange(items.SelectMany(x=>x.Artifacts));
                aggregated.Types.UnionWith(kinds);
                foreach(var group in items.SelectMany(p=>p.Preserved.Values))aggregated.Group(group.Name).Merge(group);
                list.Add(aggregated);skipped+=one.Skipped;files+=one.Files;
            }catch(Exception e)when(e is IOException or UnauthorizedAccessException or ArgumentException){
                skipped++;
                list.Add(new Project(g.Path,"不可扫描"){DisplayName=g.Name,Problem=e.Message});
            }
        }
        return new("全部 Codex 项目",list.OrderByDescending(p=>p.Bytes).ToList(),skipped,files,DateTime.Now,true);
    }

    public static List<BatchResult> Pack(Inventory scan,IEnumerable<int> indices,bool sleep,Recovery store,Action<string>? progress=null,CleanupLevel level=CleanupLevel.Standard,IReadOnlySet<string>? options=null)
    {
        var ids=indices.Distinct().ToArray();
        if(!scan.All||ids.Length==0||ids.Any(i=>i<0||i>=scan.Items.Count)||(sleep&&ids.Length!=1))
            throw new IOException("请重新选择有效的项目。");
        var targets=ids.Select(i=>scan.Items[i]).ToArray();
        var asleep=store.History(Roots(scan)).Where(r=>!r.Restored&&r.SleepPath!=null&&r.Count>0&&r.Exists)
                       .Select(r=>r.SleepPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
        List<BatchResult> results=[];
        foreach(var target in targets){
            string prefix=$"项目 {results.Count+1} / {targets.Length} · {target.Name}　";
            try{
                if(target.Problem!=null||asleep.Contains(target.Path)||!CodexCatalog.Scannable(target.Path))
                    throw new IOException("项目暂不可用、已休眠或无缓存。");
                var scoped=new Inventory(target.Path,[target],0,target.Files,scan.Scanned);
                var r=store.Execute(scoped,[0],sleep,msg=>progress?.Invoke(prefix+msg),level,options);
                results.Add(new(target.Name,target.Path,r.Count,r.Skipped,r.Saved,r.Count==0?"没有可移除的文件。":null,r.Direct,r.Warning));
            }catch(Exception e)when(e is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException){
                results.Add(new(target.Name,target.Path,0,target.Expanded(level,options).Count,0,e.Message));
            }
        }
        return results;
    }
}
