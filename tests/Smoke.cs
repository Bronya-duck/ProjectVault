using ProjectVault;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
Console.OutputEncoding=System.Text.Encoding.UTF8;
var testBase=Recognition.Boundary(Environment.CurrentDirectory)==null?Environment.CurrentDirectory:Path.GetTempPath();
string test=Path.Combine(testBase,"TestRuns",Guid.NewGuid().ToString("N"));
var titles=new List<string>();
string? error=null;
try{
    Directory.CreateDirectory(test);
    Disk.Guard(test);
    RunSuite(test,args,titles);
}catch(Exception ex){
    error=ex.GetType().Name;
    Console.Error.WriteLine($"FAIL after {titles.Count}: {ex.Message}");
    Environment.ExitCode=1;
}
try{
    var report=new {version="1.0.0",passed=error==null,count=titles.Count,error,
        windows=Environment.OSVersion.Version.ToString(),runtime=Environment.Version.ToString(),
        architecture=RuntimeInformation.ProcessArchitecture.ToString(),fs=new DriveInfo(test).DriveFormat,
        secondVolume=args.Length==2,checks=titles};
    var output=Path.Combine(test,"result.json");
    File.WriteAllText(output,JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));
    Console.WriteLine($"自测报告  {output}");
}catch(Exception ex){Console.Error.WriteLine(ex.Message);Environment.ExitCode=1;}
if(args.Length==0&&!Console.IsInputRedirected&&!Console.IsOutputRedirected){
    Console.WriteLine("按任意键退出"); Console.ReadKey(true);
}
static void RunSuite(string test,string[] options,List<string> titles){
[DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
static extern bool CreateHardLink(string link,string existing,IntPtr security);
int checks=0;
void Check(bool ok,string title){if(!ok)throw new Exception(title);titles.Add(title);Console.WriteLine($"PASS {++checks} {title}");}
string root=Path.Combine(test,"projects");
string Make(string file,string text,bool recent=false){
    var path=Path.GetFullPath(Path.Combine(root,file));Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    File.WriteAllText(path,text);
    if(!recent)File.SetLastWriteTimeUtc(path,DateTime.UtcNow.AddDays(-25));
    return path;
}
string large=new('g',300000);
var src=Make("Alpha & Beta/main.py","important");
Make("Alpha & Beta/util.py","code");
var eligible=Make("Alpha & Beta/__pycache__/main.cpython-312.pyc",large);
var fresh=Make("Alpha & Beta/__pycache__/util.cpython-312.pyc",large,true);
var missing=Make("Alpha & Beta/__pycache__/other.cpython-312.pyc","orphan");
var orig=Make("Alpha & Beta/deliveries.zip","zip");
var source2=Make("Alpha & Beta/__pycache__/main.txt","text");
Make("UE/Demo.uproject","{}");
var saved=Make("UE/Saved/SaveGames/test.sav","important");
var cache=Make("UE/DerivedDataCache/ABCD123412345678.udd",large);
var extra=Make("UE/DerivedDataCache/ABCD123412345679.udd",large);
var link=Make("UE/DerivedDataCache/ABCD12341234567A.udd",large);
var extraStream=Make("UE/DerivedDataCache/ABCD12341234567B.udd",large);
File.WriteAllText(extraStream+":more","metadata");
Check(!Disk.SingleStream(extraStream),"alternate streams excluded");
Check(CreateHardLink(Disk.NativePath(Path.Combine(root,"UE","attached.txt")),Disk.NativePath(link),IntPtr.Zero),"hardlink fixture");
var rec=new Recovery(Path.Combine(test,"home"));
var scan=Disk.Scan(root,default);
Check(scan.Items.Count==2,"scan mixed folder");
Check(scan.Items.Sum(x=>x.Count)==3,"exclude sources, recently modified, hard links, orphan and archive");
File.WriteAllText(extra,"changed");
var before=SHA256.HashData(File.ReadAllBytes(cache));
var receipt=rec.Pack(scan,[0,1],false);
Check(receipt.Removed==600000&&receipt.PackageSize<receipt.Removed,"net saving");
Check(!File.Exists(cache)&&!File.Exists(eligible)&&File.ReadAllText(extra)=="changed","changed path skipped");
Check(new[]{src,orig,fresh,missing,saved,link,source2}.All(File.Exists),"explicitly protected files unchanged");
Check(Disk.Scan(root,default).Items.Sum(p=>p.Count)==0,"recovery vault excluded");
Check(rec.History(root).Count==1,"persistent history");
File.WriteAllText(eligible,"regenerated");
var r=rec.Restore(receipt);
Check(r.restored==1&&r.conflicts==1&&File.ReadAllText(eligible)=="regenerated","no overwrite");
Check(before.SequenceEqual(SHA256.HashData(File.ReadAllBytes(cache))),"hash round trip");
var sleep=rec.Pack(Disk.Scan(root,default),new[]{0,1}.Where(i=>Disk.Scan(root,default).Items[i].Name=="UE").ToList(),true);
Check(sleep.SleepPath!=null,"hibernate");
var wake=rec.Restore(sleep);
Check(wake.restored==1&&wake.conflicts==0&&File.Exists(cache),"wake");
File.AppendAllText(receipt.Package,"tampered");
try{rec.Restore(receipt);throw new Exception("changed ZIP accepted");}catch(IOException){Check(true,"reject changed ZIP");}
scan=Disk.Scan(root,default);
using(var lease=new FileStream(cache,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){
    try{rec.Pack(scan,[0,1],false);throw new Exception("locked file");}catch(IOException){Check(true,"locked file not removed");}
}
Check(File.Exists(cache),"lock preserved");
Console.WriteLine($"Fixture volume {new DriveInfo(test).DriveFormat}");
var hidden=Make("Alpha & Beta/.codex/main.py","never scan");
Make("Alpha & Beta/.codex/__pycache__/main.cpython-311.pyc",large);
Check(Disk.Scan(root,default).Items.All(p=>p.Candidates.All(c=>!c.Path.Contains(".codex"))),"protect Codex directory in parent scan");
try{Disk.RootOK(Path.GetDirectoryName(hidden)!);throw new Exception("Codex root should be rejected");}catch(IOException){Check(true,"reject Codex folder as cleanup root");}
Check(CodexCatalog.Normalize(@"\\?\"+root)==root && CodexCatalog.Normalize(@"\\server\folder")=="","extended local path and remote exclusion");
var tempHome=Path.Combine(test,"fakeHome");Directory.CreateDirectory(tempHome);
var localId=Guid.NewGuid().ToString();
var line=System.Text.Json.JsonSerializer.Serialize(new{id=localId,thread_name="临时样例",updated_at="2026-12-12T00:00:00Z"});
File.WriteAllText(Path.Combine(tempHome,"session_index.jsonl"),line+"\n"+line+"\n{");
var dir=Path.Combine(tempHome,"generated_images",localId);Directory.CreateDirectory(dir);File.WriteAllBytes(Path.Combine(dir,"sample.png"),new byte[1024]);
var catalog=CodexCatalog.Discover(tempHome);
Check(catalog.Groups.Single().Threads.Single().Images==1024,"fallback index deduplicated, corrupt row ignored, generated images attributed");
Check(!catalog.Groups[0].CanScan&&catalog.Groups[0].Threads[0].LogBytes==null,"missing cwd or log not treated as a scan target");
var parent=Make("parent/a.py","source");
var child=Make("parent/nested/b.py","source");
var other=Make("other/c.py","source");
var unused=Make("loose/d.py","source");
var parentCache=Make("parent/__pycache__/a.cpython-312.pyc",large);
var childCache=Make("parent/nested/__pycache__/b.cpython-312.pyc",large);
var otherCache=Make("other/__pycache__/c.cpython-312.pyc",large);
var looseCache=Make("loose/__pycache__/d.cpython-312.pyc",large);
CodexGroup Registered(string f)=>new(Path.GetDirectoryName(f)!,"Sample",true,Guid.NewGuid().ToString());
CodexGroup[] roots=[Registered(parent),Registered(child),Registered(parent),Registered(other),new(Path.Combine(test,"gone"),"Gone",true,"gone"),new(Path.GetDirectoryName(unused)!,"loose",false,"")];
var multi=Workspace.Scan(roots,default);
Check(multi.All&&multi.Items.Count==4&&multi.Items.Count(p=>p.Problem!=null)==1,"duplicate root filtered, unavailable listed, loose excluded");
Check(multi.Files==6&&multi.Items.Sum(x=>x.Count)==3&&multi.Items.All(x=>x.Count<=1),"nested project files counted once");
int Pick(string f)=>multi.Items.FindIndex(x=>x.Path==Path.GetDirectoryName(f));
var first=Workspace.Pack(multi,[Pick(parent)],false,rec);
Check(first.Single().Files==1&&!File.Exists(parentCache)&&File.Exists(childCache)&&File.Exists(otherCache),"single selected project only");
var rest=Workspace.Pack(multi,[Pick(other),Pick(child),Pick(child)],false,rec);
Check(rest.Count==2&&rest.Sum(x=>x.Files)==2&&File.Exists(looseCache)&&!File.Exists(childCache)&&!File.Exists(otherCache),"multi select applied once each");
var ledger=rec.History(Workspace.Roots(multi));
Check(ledger.Count==3&&ledger.Select(r=>r.Root).Distinct().Count()==3,"one recovery file per root");
foreach(var item in ledger)rec.Restore(item);
Check(new[]{parentCache,childCache,otherCache}.All(f=>File.ReadAllText(f)==large),"per-project recovery across roots");
multi=Workspace.Scan(roots,default);
File.AppendAllText(childCache,"new");
var batch=Workspace.Pack(multi,Enumerable.Range(0,multi.Items.Count).Where(i=>multi.Items[i].Count>0),false,rec);
Check(batch.Count(x=>x.Files==1)==2&&batch.Count(x=>x.Problem!=null)==1&&File.Exists(childCache)&&File.Exists(looseCache),"full batch skips changed project without blocking others");
var deepSrc=Make("more/code.py","important");
var recentBytecode=Make("more/__pycache__/code.cpython-312.pyc",large);
File.SetLastWriteTimeUtc(recentBytecode,DateTime.UtcNow.AddHours(-2));
var unitCache=Make("more/.pytest_cache/v/cache/nodeids",large);
var mypy=Make("more/.mypy_cache/3.12/code.data.json",large);
var ruff=Make("more/.ruff_cache/0.9.2/123456",large);
var protectedFiles=new[]{deepSrc,Make("more/.pytest_cache/v/cache/other","important"),
    Make("more/.mypy_cache/3.12/source.json","important"),Make("more/.ruff_cache/0.9.2/6789","fresh",true),
    Make("more/node_modules/.pytest_cache/v/cache/nodeids",large),Make("more/.codex/.pytest_cache/v/cache/nodeids",large)};
var more=Path.GetDirectoryName(deepSrc)!;
var deepScan=Disk.Scan(more,default);
Check(deepScan.Items.Single().Count==0&&deepScan.Items.Single().Expanded().Count==4,"extended rules and age boundaries");
try{rec.Pack(deepScan,[0],false);throw new Exception("standard included extra files");}catch(IOException){Check(true,"standard excludes extra files");}
var packed=rec.Pack(deepScan,[0],false,level:CleanupLevel.Deep);
Check(packed.Count==4&&packed.Level=="Deep"&&packed.Exists&&protectedFiles.All(File.Exists),"deep cleanup has verified ZIP");
Check(rec.Restore(packed).restored==4&&File.Exists(recentBytecode),"deep cleanup is reversible");
var webMarker=Make("web/package.json","{}");
var packCache=Make("web/.next/cache/webpack/client-production/0.pack","tiny");
var another=Make("web/.next/cache/webpack/client-production/manual.pack",large);
var webDir=Path.GetDirectoryName(webMarker)!;
var plan=Workspace.Scan([Registered(deepSrc),Registered(webMarker)],default);
Check(plan.Items.Sum(p=>p.Expanded().Count)==5,"deep-only projects in multi-root plan");
try{rec.Pack(deepScan,[0],true,level:CleanupLevel.Purge);throw new Exception("permanent sleep");}catch(IOException){Check(true,"permanent sleep rejected");}
File.AppendAllText(mypy,"edited");
List<BatchResult> removed;
using(var held=new FileStream(ruff,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){
    removed=Workspace.Pack(plan,[0,1],false,rec,level:CleanupLevel.Purge);
}
Check(removed.Count==2&&removed.Sum(p=>p.Files)==3&&removed.Sum(p=>p.Skipped)==2,"permanent removal with changed and locked files skipped");
Check(!File.Exists(recentBytecode)&&!File.Exists(unitCache)&&!File.Exists(packCache)&&!Directory.Exists(Path.Combine(webDir,Disk.VaultName)),"permanent saves no ZIP, even on tiny files");
Check(protectedFiles.Append(mypy).Append(ruff).Append(another).Append(webMarker).Append(packed.Package).All(File.Exists),"keep sources, new files, old backups and other data");
var irreversible=rec.History(webDir).Single();
Check(irreversible.Permanent&&!irreversible.Exists&&irreversible.PackageSize==0&&irreversible.Count==1,"non-restorable history recorded");
try{rec.Restore(irreversible);throw new Exception("permanent restored");}catch(IOException){Check(true,"permanent receipt cannot be restored");}
var defaultIndex=Make("dotnet/Sample.csproj","project");
var assets=Make("dotnet/obj/project.assets.json",large);
var shader=Make("unity/Library/ShaderCache/ab/0123456789abcdef.bin",large);
Directory.CreateDirectory(Path.Combine(root,"unity","Assets"));Directory.CreateDirectory(Path.Combine(root,"unity","ProjectSettings"));
Make("rust/Cargo.toml","[package]");
var rust=Make("rust/target/debug/incremental/demo/s-123/query-cache.bin",large);
var moreScan=Disk.Scan(root,default);
Check(new[]{assets,shader,rust}.All(f=>moreScan.Items.SelectMany(p=>p.Additional).Any(c=>c.Path==f)),".NET Unity and Rust extended rules");
Check(!moreScan.Items.SelectMany(p=>p.Expanded().Candidates).Any(c=>c.Path==link||c.Path==extraStream||c.Path==missing),"high levels retain link, stream and source safeguards");
var vendored=Make("vendor/dep/main.py","source");
Make("vendor/dep/__pycache__/main.cpython-312.pyc",large);
Check(Disk.Scan(Path.GetDirectoryName(vendored)!,default).Items.Single().Expanded().Count==0,"registered dependency subdirectory protected");
var project5=Make("art/App.csproj","<Project/>");
var artifactRoot=Path.GetDirectoryName(project5)!;
var binCopy=Make("art/bin/Debug/net9.0/App.dll",large);
var objCopy=Make("art/obj/Debug/net9.0/App.dll",large);
var different=Make("art/obj/Debug/net9.0/App.pdb","X");
Make("art/bin/Debug/net9.0/App.pdb","Y");
var listFile=Make("art/obj/Debug/net9.0/App.csproj.FileListAbsolute.txt","generated");
var shaders=Make("art/.godot/shader_cache/CanvasShaderRD/"+new string('a',64)+"/"+new string('f',40)+".d3d12.cache",large);
var safe=Make("art/outputs/.godot/shader_cache/CanvasShaderRD/"+new string('a',64)+"/"+new string('f',40)+".cache",large);
var gameLog=Make("art/.local/sessions/abc/game.log",large);
var notLog=Make("art/.local/sessions/abc/saved.log",large);
var freshLog=Make("art/.local/sessions/other/game.log",large,true);
var three=Workspace.Scan([Registered(project5)],default);
var item5=three.Items.Single();
Check(item5.Count==0&&item5.Expanded().Count==3&&item5.Expanded(CleanupLevel.Purge).Count==3,"both higher levels include intermediates");
var cleaned=Workspace.Pack(three,[0],false,rec,level:CleanupLevel.Purge);
Check(cleaned.Single().Files==3&&new[]{objCopy,listFile,shaders}.All(f=>!File.Exists(f)),"non-cache intermediate files removed");
Check(new[]{binCopy,different,gameLog,freshLog,notLog,safe,project5}.All(File.Exists),"output, mismatch and unselected logs remain");
var logSet=new HashSet<string>{Path.Combine(artifactRoot,".local","sessions")};
var logResult=Workspace.Pack(Workspace.Scan([Registered(project5)],default),[0],false,rec,level:CleanupLevel.Purge,options:logSet);
Check(logResult.Single().Files==1&&!File.Exists(gameLog)&&File.Exists(freshLog)&&File.Exists(notLog),"only opt-in old logs");
Make("art/run.py","source");
Make("art/clips/test/plan.json","{}");
Make("art/clips/test/story.py","source");
Make("art/clips/test/segs/0001/bake.json","{}");
var frame5=Make("art/clips/test/segs/0001/frames/0001.png","frame");
var keep5=Make("art/clips/test/segs/0001/frames/drawing.png","original");
var preview5=Make("art/clips/test/preview.mp4",large);
Check(Artifact.Identify(new(frame5),DateTime.UtcNow)==null,"preview is not proof of final render");
var final5=Make("art/clips/test/final.mp4",large,true);
Check(Artifact.Identify(new(frame5),DateTime.UtcNow)==null,"reject malformed MP4");
void WriteBoxes(string path){
    using var stream=File.Create(path);
    foreach(var (tag,size) in new[]{("ftyp",32),("moov",1024),("mdat",80000)}){
        stream.Write(BitConverter.GetBytes(System.Net.IPAddress.HostToNetworkOrder(size)));
        stream.Write(System.Text.Encoding.ASCII.GetBytes(tag));stream.Write(new byte[size-8]);
    }
}
WriteBoxes(final5);
var clipKeys=new HashSet<string>{Path.GetDirectoryName(final5)!};
var framePlan=Disk.Scan(artifactRoot,default);
Check(framePlan.Items.Single().Expanded().Count==0&&framePlan.Items.Single().Expanded(CleanupLevel.Purge).Count==1,"deep preserves frames without a segment, purge can still select them");
File.SetLastWriteTimeUtc(final5,DateTime.UtcNow.AddDays(-35));
var skipped5=rec.Pack(framePlan,[0],false,level:CleanupLevel.Purge,options:clipKeys);
Check(skipped5.Count==0&&skipped5.Skipped==1&&File.Exists(frame5),"changed or older movie blocks frame removal");
WriteBoxes(final5);
var frameResult=rec.Pack(Disk.Scan(artifactRoot,default),[0],false,level:CleanupLevel.Purge,options:clipKeys);
Check(frameResult.Count==1&&!File.Exists(frame5)&&new[]{final5,preview5,keep5,binCopy}.All(File.Exists),"only numbered frames, final preserved");
Make("cmake/CMakeLists.txt","source");
Make("cmake/build/build.ninja","generated");
Make("cmake/build/CMakeCache.txt","generated");
var object5=Make("cmake/build/CMakeFiles/game.dir/src/game.cpp.obj","compiled");
Check(Artifact.Identify(new(object5),DateTime.UtcNow)==null,"missing CMake source excluded");
Make("cmake/src/game.cpp","source");
Check(Artifact.Identify(new(object5),DateTime.UtcNow)!=null,"CMake object with source and build configuration");
string mixedRoot=Path.GetDirectoryName(Make("mixed/entry.py","source"))!;
var mixedCache=Make("mixed/__pycache__/entry.cpython-312.pyc",large);
var mixedShader=Make("mixed/.godot/shader_cache/CanvasShaderRD/"+new string('b',64)+"/"+new string('a',40)+".cache",large);
var retainedLog=Make("mixed/.local/sessions/demo/game.log",large);
var mixScan=Disk.Scan(mixedRoot,default);
Check(mixScan.Items.Single().Expanded(CleanupLevel.Deep,new HashSet<string>{Path.Combine(mixedRoot,".local","sessions")}).Count==2,"deep excludes old logs even with injected choice");
try{rec.Execute(mixScan,[0],true,null,CleanupLevel.Deep,null);throw new Exception("destructive sleep allowed");}catch(IOException){Check(File.Exists(mixedShader),"sleep never deletes intermediates");}
var mixResult=rec.Execute(mixScan,[0],false,null,CleanupLevel.Deep,null);
Check(mixResult.Count==2&&mixResult.Direct==1&&mixResult.Saved>large.Length&&!File.Exists(mixedCache)&&!File.Exists(mixedShader)&&File.Exists(retainedLog),"deep mixed plan has net savings");
var hist=rec.History(mixedRoot);
Check(hist.Count==2&&hist.Single(r=>r.Permanent).Level=="Intermediate"&&hist.Single(r=>!r.Permanent).Count==1,"separate receipts");
Check(rec.Restore(hist.Single(r=>!r.Permanent)).restored==1&&File.Exists(mixedCache)&&!File.Exists(mixedShader),"ZIP restores only caches");
var mixRetry=Make("mixed/.godot/shader_cache/CanvasShaderRD/"+new string('b',64)+"/"+new string('b',40)+".cache",large);
Make("mixed/__pycache__/entry.cpython-312.pyc","a");
var retry=rec.Execute(Disk.Scan(mixedRoot,default),[0],false,null,CleanupLevel.Deep,null);
Check(retry.Direct==1&&retry.Skipped==1&&retry.Warning!=null&&!File.Exists(mixRetry)&&File.Exists(mixedCache),"ZIP without savings cannot block intermediate removal");
var join=Make("art/clips/test/video_parts/final.ffconcat","parts");
var segment=Make("art/clips/test/video_parts/seg_01.mp4","part");
Make("art/clips/test/segs/1/bake.json","{}");
var orphanPart=Make("art/clips/test/video_parts/seg_12.mp4","unknown");
var segScan=Workspace.Scan([Registered(project5)],default);
var segResult=Workspace.Pack(segScan,[0],false,rec,level:CleanupLevel.Deep);
Check(segResult.Single().Direct==0&&File.Exists(segment)&&File.Exists(orphanPart)&&File.Exists(join)&&File.Exists(final5),"deep keeps encoded segments");
var middle=Make("art/clips/test/video_parts/seg_01.mp4","part",true);
Check(Artifact.Identify(new(middle),DateTime.UtcNow)==null,"recent intermediate excluded");
File.SetLastWriteTimeUtc(middle,DateTime.UtcNow.AddHours(-2));
Check(Artifact.Identify(new(middle),DateTime.UtcNow)!=null,"eligible after one hour");
var clipFrames=Enumerable.Range(1,21).Select(i=>Make($"art/clips/test/segs/1/frames/{i:D4}.png",large)).ToArray();
void SegmentVersion(){
    WriteBoxes(segment);
    File.SetLastWriteTimeUtc(segment,DateTime.UtcNow.AddDays(-3));
}
SegmentVersion();
var retention=Workspace.Scan([Registered(project5)],default);
var picked=retention.Items.Single();
Check(picked.Expanded().Count==17&&picked.Expanded(CleanupLevel.Purge).Count==22,"first last and numbered samples retained only in deep");
Check(picked.Expanded(CleanupLevel.Deep,new HashSet<string>()).Count==0,"render opt-out honored");
File.AppendAllText(segment,"changed");
var stale=Workspace.Pack(retention,[0],false,rec,level:CleanupLevel.Deep);
Check(stale.Single().Files==0&&clipFrames.All(File.Exists),"stale segment blocks frame deletion");
SegmentVersion();
var kept=Workspace.Pack(Workspace.Scan([Registered(project5)],default),[0],false,rec,level:CleanupLevel.Deep);
Check(kept.Single().Files==17&&File.Exists(segment)&&clipFrames.Where(File.Exists).SequenceEqual(new[]{clipFrames[0],clipFrames[9],clipFrames[19],clipFrames[20]}),"actual deep removal preserves correct frames and video part");
var again=Workspace.Scan([Registered(project5)],default);
Check(again.Items.Single().Expanded().Count==0&&again.Items.Single().Expanded(CleanupLevel.Purge).Count==5,"repeated deep scans do not erode sample");
var purgeKept=Workspace.Pack(again,[0],false,rec,level:CleanupLevel.Purge);
Check(purgeKept.Single().Files==5&&!File.Exists(segment)&&!clipFrames.Any(File.Exists)&&File.Exists(final5)&&File.Exists(orphanPart),"purge can remove matched remnants while retaining final");
File.SetLastWriteTimeUtc(object5,DateTime.UtcNow.AddHours(-3));
var freshObject=Disk.Scan(Path.Combine(root,"cmake"),default).Items.Single();
Check(freshObject.Expanded().Count==0&&freshObject.Expanded(CleanupLevel.Purge).Count==1,"recent generated object reserved for purge");
// One registered root includes unrelated modules and protected lookalikes.
var monorepo=Make("poly/package.json","{}");
var notice=Make("poly/README.md","intro");
var tsConfig=Make("poly/client/tsconfig.json","{}");
var tsIndex=Make("poly/client/tsconfig.tsbuildinfo","{\"version\":\"5\",\"fileNames\":[\"a.ts\"],\"fileInfos\":[]}");
var tsFake=Make("poly/client/manual.tsbuildinfo","not a build index");
var subIndex=Make("poly/server/ui/.next/cache/.tsbuildinfo",large);
Make("poly/server/pyproject.toml","[project]");
Make("poly/server/ui/package.json","{}");
var pySource=Make("poly/server/src/demo/helper.py","print('example')");
var pyGenerated=Make("poly/server/build/lib/demo/helper.py","print('example')");
var pyEdited=Make("poly/server/build/lib/demo/manual.py","edited");
Make("poly/server/src/demo/manual.py","origin");
var tex=Make("poly/report/notes.tex","document");
var pdf=Make("poly/report/notes.pdf","%PDF-1.7");
var aux=Make("poly/report/notes.aux",@"\relax");
var auxFake=Make("poly/report/unknown.aux",@"\relax");
var checkpoint=Make("poly/experiments/checkpoints/run.pt",large);
var resultSet=Make("poly/benchmark-results/batch/fit.bin",large);
var protectedClone=Make("poly/outputs/demo/__pycache__/keep.cpython-312.pyc",large);
Make("poly/outputs/demo/keep.py","keep");
var resource=Make("poly/Assets/work/notes.aux",@"\relax");
Make("poly/Assets/work/notes.tex","source");Make("poly/Assets/work/notes.pdf","%PDF-1.7");
var draft=Make("poly/report/final.tmp.pdf",large);
var original=Make("poly/report/final.pdf",large);
var draftDifferent=Make("poly/report/different.pdf.tmp","aaa");Make("poly/report/different.pdf","bbb");
var unnamed=Make("poly/tmp/work/unknown.dat",large);
string ClassFixture(string name){
    var path=Make(name,"placeholder");
    File.WriteAllBytes(path,[0xca,0xfe,0xba,0xbe,0,0,0,61,0,1]);File.SetLastWriteTimeUtc(path,DateTime.UtcNow.AddDays(-4));
    return path;
}
Make("poly/core/pom.xml","<project/>");
var jsrc=Make("poly/core/src/main/java/pkg/Test.java","class Test {}");
var javac=ClassFixture("poly/core/target/classes/pkg/Test$Nested.class");
var nocode=ClassFixture("poly/core/target/classes/pkg/Unknown.class");
var invalidClass=Make("poly/core/target/classes/pkg/Test.class","handwritten");
Make("poly/mobile/build.gradle.kts","plugins {}");
Make("poly/mobile/src/main/kotlin/mobile/Main.kt","class Main");
var kt=ClassFixture("poly/mobile/build/classes/kotlin/main/mobile/Main.class");
Make("poly/rust/Cargo.toml","[package]");Make("poly/rust/src/main.rs","fn main(){}");
var rsDep=Make("poly/rust/target/debug/incremental/tool-x/s-foo/dep-graph.bin",large);
var rsObj=Make("poly/rust/target/debug/incremental/tool-x/s-foo/demo.o","object");
var poly=Workspace.Scan([Registered(monorepo)],default);
var project8=poly.Items.Single();
Check(new[]{"Maven","Gradle","TypeScript","Rust","Python","LaTeX","Node.js"}.All(project8.Types.Contains),"recognize multiple nested stacks under one project");
var deep8=project8.Expanded().Candidates.Select(c=>c.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
Check(new[]{javac,kt,pyGenerated,tsIndex,rsObj,aux,draft}.All(deep8.Contains),"verified intermediates across independent build systems");
Check(deep8.Contains(subIndex)&&deep8.Contains(rsDep),"nested module retains its own cache rules");
var kept8=new[]{tsFake,pyEdited,pySource,auxFake,pdf,tex,checkpoint,resultSet,protectedClone,resource,original,draftDifferent,unnamed,nocode,invalidClass,notice,monorepo};
Check(!kept8.Any(deep8.Contains),"source, final, modified copies, archive, inputs and uncertain files protected");
Check(project8.Preserved.Values.Sum(k=>k.Count)+project8.Candidates.Count+project8.Additional.Count+project8.Artifacts.Count==project8.Files,"all counted files assigned once");
Check(project8.Preserved.Values.Sum(k=>k.Bytes)+project8.Candidates.Concat(project8.Additional).Concat(project8.Artifacts).Sum(c=>c.Size)==project8.Bytes,"retention bytes balance");
Check(project8.Preserved.ContainsKey("数据与模型")&&project8.Preserved.ContainsKey("交付与发布")&&project8.Preserved.ContainsKey("用途未确认"),"protected and unknown reasons available");
File.AppendAllText(original,"changed");File.AppendAllText(pySource,"changed");
File.Move(jsrc,jsrc+".moved");File.Move(tsConfig,tsConfig+".moved");
var run8=Workspace.Pack(poly,[0],false,rec,level:CleanupLevel.Deep).Single();
Check(new[]{draft,pyGenerated,javac,tsIndex}.All(File.Exists)&&run8.Skipped>=4,"revalidate changed final, source and marker");
Check(kept8.All(File.Exists)&&!File.Exists(kt)&&!File.Exists(aux)&&!File.Exists(rsObj),"mixed deletion only removes confirmed generated files");
Check(rec.History(Path.GetDirectoryName(monorepo)!).Any(x=>x.Permanent)&&run8.Direct==3,"intermediate actions recorded separately");

// Mutate candidates after preview, before the irreversible operation.
var guardSource=Make("双盘 复测/guard.py","print('OK')");
var guardDir=Path.GetDirectoryName(guardSource)!;
var unchanged=Make("双盘 复测/__pycache__/guard.cpython-312.pyc",large);
string Probe(string name){
    Make($"双盘 复测/{name}.py","print(1)");
    return Make($"双盘 复测/__pycache__/{name}.cpython-312.pyc",large);
}
var rewritten=Probe("rewritten");
var replaced=Probe("replaced");
var linked=Probe("linked");
var withStream=Probe("stream");
var disappeared=Probe("missing");
var protection=Workspace.Scan([Registered(guardSource)],default);
Check(protection.Items.Single().Expanded(CleanupLevel.Purge).Count==6,"six candidates in isolated Unicode project");
var originalTime=File.GetLastWriteTimeUtc(rewritten);
Thread.Sleep(25);
var alternate=new string('z',large.Length);
File.WriteAllText(rewritten,alternate);
File.SetLastWriteTimeUtc(rewritten,originalTime);
var previousTime=File.GetLastWriteTimeUtc(replaced);
File.Move(replaced,replaced+".before");
File.WriteAllText(replaced,alternate);
File.SetLastWriteTimeUtc(replaced,previousTime);
var secondName=Path.Combine(guardDir,"copy.txt");
Check(CreateHardLink(Disk.NativePath(secondName),Disk.NativePath(linked),IntPtr.Zero),"hard link added after preview");
File.WriteAllText(withStream+":new","preserve");
File.Move(disappeared,disappeared+".moved");
var executed=Workspace.Pack(protection,[0],false,rec,level:CleanupLevel.Purge).Single();
Check(executed.Files==1 && executed.Skipped==5 && !File.Exists(unchanged),"purge skips changed candidates and only removes unchanged one");
Check(File.ReadAllText(rewritten)==alternate,"same length and restored timestamp cannot mask a change");
Check(File.ReadAllText(replaced)==alternate && File.ReadAllText(replaced+".before")==large,"same path replacement preserved");
Check(File.Exists(linked)&&File.Exists(secondName)&&File.ReadAllText(withStream+":new")=="preserve","new links and alternate streams preserved");
Check(File.Exists(disappeared+".moved")&&File.ReadAllText(guardSource)=="print('OK')","renamed file and source survive");
Check(Workspace.Pack(protection,[0],false,rec,level:CleanupLevel.Purge).Single().Files==0,"replay of stale purge removes nothing");
var deepFolder="long/"+new string('a',110)+"/"+new string('b',95);
var farSource=Make(deepFolder+"/longname.py","source");
var farCache=Make(deepFolder+"/__pycache__/longname.cpython-312.pyc",large);
var longPlan=Workspace.Scan([Registered(farSource)],default);
Check(farCache.Length>260&&longPlan.Items.Single().Count==1,"long path preview");
var farRun=Workspace.Pack(longPlan,[0],false,rec).Single();
Check(farRun.Files==1&&!File.Exists(farCache)&&File.Exists(farSource),"long path cleanup");
Check(rec.Restore(rec.History(Path.GetDirectoryName(farSource)!).Single()).restored==1&&File.ReadAllText(farCache)==large,"long path restore");
if(options is ["--second",var folder]){
    var otherVolume=Path.GetFullPath(folder);
    Disk.RootOK(otherVolume);
    if(Path.GetPathRoot(otherVolume)!.Equals(Path.GetPathRoot(test),StringComparison.OrdinalIgnoreCase))
        throw new IOException("第二个测试目录必须在另一个本地卷上。");
    var firstRoot=Path.Combine(test,"first","同名工程");
    var secondRoot=Path.Combine(otherVolume,"PV-"+Guid.NewGuid().ToString("N"),"同名工程");
    string Twin(string dir){
        Directory.CreateDirectory(Path.Combine(dir,"__pycache__"));
        Disk.Guard(dir);
        File.WriteAllText(Path.Combine(dir,"demo.py"),"source");
        var path=Path.Combine(dir,"__pycache__","demo.cpython-312.pyc");
        File.WriteAllText(path,large);
        File.SetLastWriteTimeUtc(path,DateTime.UtcNow.AddDays(-5));
        return path;
    }
    var firstCache=Twin(firstRoot);var secondCache=Twin(secondRoot);
    Inventory Both()=>Workspace.Scan([Registered(Path.Combine(firstRoot,"demo.py")),Registered(Path.Combine(secondRoot,"demo.py"))],default);
    var both=Both();
    Check(both.Items.Count==2&&both.Items.All(i=>i.Count==1),"identical names on two NTFS volumes scanned separately");
    var dualBatch=Workspace.Pack(both,[0,1],false,rec);
    Check(dualBatch.Count==2&&dualBatch.All(i=>i.Files==1)&&!File.Exists(firstCache)&&!File.Exists(secondCache),"two-volume standard cleanup");
    Check(rec.Restore(rec.History(secondRoot).Single()).restored==1&&File.ReadAllText(secondCache)==large&&!File.Exists(firstCache),"restore only second volume");
    Check(rec.Restore(rec.History(firstRoot).Single()).restored==1&&File.ReadAllText(firstCache)==large,"restore first volume");
    var scoped=Both();
    Workspace.Pack(scoped,[scoped.Items.FindIndex(p=>p.Path==secondRoot)],false,rec,level:CleanupLevel.Purge);
    Check(File.Exists(firstCache)&&!File.Exists(secondCache)&&File.Exists(Path.Combine(secondRoot,"demo.py")),"purge scoped to single selected volume");
}else if(options.Length!=0&&options is not ["--batch"]){throw new ArgumentException("Use --batch or --second <directory>");}
Console.WriteLine($"PASS total={checks} runtime={Environment.Version} arch={RuntimeInformation.ProcessArchitecture} windows={Environment.OSVersion.Version} fs={new DriveInfo(test).DriveFormat}");
}
