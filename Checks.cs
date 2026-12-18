using System;
static class Checks
{
    public static bool Run(){
        const string line="""{"type":"event_msg","timestamp":"2026-12-18T00:00:00Z","payload":{"type":"token_count","rate_limits":{"limit_id":"codex","primary":{"used_percent":25,"window_minutes":300,"resets_at":1800000000},"secondary":null}}}""";
        var l=Snapshot.Parse(line)?.Primary;
        return l!=null && l.Left==75 && l.Pace(l.Reset.AddMinutes(-150))==50 &&
            l.Remaining(l.Reset)=="—" && Snapshot.Parse(line[..^5])==null &&
            Snapshot.Parse(line.Replace("codex","other"))==null && Snapshot.Parse(line.Replace(":25,",":101,"))==null;
    }
}
