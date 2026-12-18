using System;
static class Checks
{
    public static bool Run(){
        const string line="""{"type":"event_msg","timestamp":"2026-12-18T00:00:00Z","payload":{"type":"token_count","rate_limits":{"limit_id":"codex","primary":{"used_percent":25,"window_minutes":300,"resets_at":1800000000},"secondary":null}}}""";
        var l=Snapshot.Parse(line)?.Primary;
        var test=System.IO.Directory.CreateTempSubdirectory("PulseCheck");
        var original=Environment.GetEnvironmentVariable("CODEX_HOME");
        try{
            Environment.SetEnvironmentVariable("CODEX_HOME",test.FullName);
            var file=System.IO.Path.Combine(test.CreateSubdirectory("sessions").FullName,"test.jsonl");
            System.IO.File.WriteAllText(file,line+Environment.NewLine);
            using var source=new Source();
            if(source.Load(false)?.Primary?.Left!=75)return false;
            System.IO.File.AppendAllText(file,line.Replace("00:00:00Z","00:00:01Z").Replace(":25,",":35,"));
            if(!System.Threading.SpinWait.SpinUntil(()=>source.Load(false)?.Primary?.Left==65,1000))return false;
            System.IO.File.Delete(file);
        }finally{
            Environment.SetEnvironmentVariable("CODEX_HOME",original);
            if(test.GetFiles("*",System.IO.SearchOption.AllDirectories).Length==0){
                test.GetDirectories()[0].Delete();
                test.Delete();
            }
        }
        return Pulse.Fit(-1500,344,-1920,0)==0 && Pulse.Fit(2400,344,1920,3840)==0 &&
            Pulse.Fit(-3000,344,0,1920)==3000 && Pulse.Fit(1000,290,0,1080)==-210 && l!=null && l.Left==75 && l.Pace(l.Reset.AddMinutes(-150))==50 &&
            l.Remaining(l.Reset)=="—" && Snapshot.Parse(line[..^5])==null &&
            Snapshot.Parse(line.Replace("codex","other"))==null && Snapshot.Parse(line.Replace(":25,",":101,"))==null;
    }
}
