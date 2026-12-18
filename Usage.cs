using System;
using System.IO;
using System.Linq;
using System.Text.Json;

record Limit(double Used, int Minutes, DateTimeOffset Reset)
{
    public double Left => 100 - Used;
    public double Pace(DateTimeOffset now) => Math.Clamp((Reset-now).TotalMinutes / Minutes * 100,0,100);
    public string Name => Minutes switch { 10080 => "Weekly", 300 => "5-hour", _ when Minutes%60==0 => $"{Minutes/60}-hour", _ => $"{Minutes} min" };
    public string Remaining(DateTimeOffset now) => Reset <= now ? "—" : $"{Left:0.#}%";
}
record Snapshot(DateTimeOffset At, string Plan, Limit? Primary, Limit? Secondary)
{
    static Limit? ReadLimit(JsonElement obj,string key)
    {
        if(!obj.TryGetProperty(key,out var l) || l.ValueKind!=JsonValueKind.Object ||
           !l.TryGetProperty("used_percent",out var u) || !l.TryGetProperty("window_minutes",out var m) ||
           !l.TryGetProperty("resets_at",out var r) || !u.TryGetDouble(out var used) || used is <0 or >100 ||
           !m.TryGetInt32(out var mins) || mins<=0 || !r.TryGetInt64(out var reset)) return null;
        return new(used,mins,DateTimeOffset.FromUnixTimeSeconds(reset));
    }
    public static Snapshot? Parse(string line)
    {
        if(!line.Contains("\"token_count\"") || !line.Contains("\"rate_limits\"")) return null;
        try
        {
            using var doc=JsonDocument.Parse(line);
            var root=doc.RootElement;
            var p=root.GetProperty("payload");
            if(root.GetProperty("type").GetString()!="event_msg" || p.GetProperty("type").GetString()!="token_count") return null;
            var limits=p.GetProperty("rate_limits");
            if(limits.ValueKind!=JsonValueKind.Object || (limits.TryGetProperty("limit_id",out var id) && id.GetString() is not (null or "codex"))) return null;
            var a=ReadLimit(limits,"primary");
            var b=ReadLimit(limits,"secondary");
            if(a==null && b==null) return null;
            return new(root.GetProperty("timestamp").GetDateTimeOffset(), limits.TryGetProperty("plan_type",out var plan)?plan.GetString()??"":"",a,b);
        }
        catch(Exception e) when(e is JsonException or InvalidOperationException or System.Collections.Generic.KeyNotFoundException or FormatException or ArgumentException) {return null;}
    }
}
class Source : IDisposable
{
    readonly string folder=Path.Combine(Environment.GetEnvironmentVariable("CODEX_HOME") ??
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex"),"sessions");
    FileSystemWatcher? watcher;
    volatile bool dirty=true;
    DateTime nextScan;
    void Watch(){
        if(watcher!=null)return;
        var w=new FileSystemWatcher(folder){
            IncludeSubdirectories=true,
            NotifyFilter=NotifyFilters.FileName|NotifyFilters.DirectoryName|NotifyFilters.LastWrite|NotifyFilters.Size
        };
        w.Changed+=(_,_)=>dirty=true;
        w.Created+=(_,_)=>dirty=true;
        w.Deleted+=(_,_)=>dirty=true;
        w.Renamed+=(_,_)=>dirty=true;
        w.Error+=(_,_)=>dirty=true;
        try{w.EnableRaisingEvents=true;watcher=w;}
        catch(Exception e) when(e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception){w.Dispose();}
    }
    public void Dispose()=>watcher?.Dispose();
    string? signature;
    Snapshot? cached;
    public Snapshot? Load(bool force)
    {
        if(!Directory.Exists(folder)){watcher?.Dispose();watcher=null;dirty=true;return null;}
        Watch();
        if(!force && watcher!=null && !dirty && DateTime.UtcNow<nextScan)return cached;
        dirty=false;
        var files=new DirectoryInfo(folder).EnumerateFiles("*.jsonl",new EnumerationOptions{
            RecurseSubdirectories=true, AttributesToSkip=FileAttributes.ReparsePoint, IgnoreInaccessible=true
        }).OrderByDescending(f=>f.LastWriteTimeUtc).Take(12).ToList();
        var stamp=string.Join("|",files.Select(f=>$"{f.FullName}:{f.LastWriteTimeUtc.Ticks}:{f.Length}"));
        nextScan=DateTime.UtcNow.AddSeconds(30);
        if(!force && stamp==signature) return cached;
        Snapshot? best=null;
        foreach(var f in files)
        {
            if(best!=null && best.At.UtcDateTime>f.LastWriteTimeUtc.AddSeconds(2)) break;
            try
            {
                using var stream=new FileStream(f.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
                stream.Position=Math.Max(0,stream.Length-2*1024*1024);
                using var reader=new StreamReader(stream);
                if(stream.Position>0) reader.ReadLine();
                while(reader.ReadLine() is string line)
                    if(Snapshot.Parse(line) is {} s && (best==null || s.At>best.At)) best=s;
            }
            catch(IOException){stamp=null;}
            catch(UnauthorizedAccessException){stamp=null;}
        }
        if(stamp==null)dirty=true;
        signature=stamp;
        return cached=best;
    }
}
