using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;
class UsageChecks {
    static void Ensure(bool ok,string name) { if(!ok) throw new Exception(name); }
    static string E(DateTimeOffset when,long total,long n) {
        return "{\"timestamp\":\""+when.ToUniversalTime().ToString("o")+"\",\"type\":\"event_msg\",\"payload\":{\"type\":\"token_count\",\"info\":{\"total_token_usage\":{\"total_tokens\":"+total+"},\"last_token_usage\":{\"total_tokens\":"+n+",\"input_tokens\":"+(n-1)+",\"output_tokens\":1}}}}\n";
    }
    static int Main(string[] args) {
        DateTimeOffset now=DateTimeOffset.FromUnixTimeSeconds(1800000000);
        var w=Quota.FromReply(@"{""id"":2,""result"":{""rateLimitsByLimitId"":{""codex"":{""limitId"":""codex"",""primary"":{""windowDurationMins"":10080,""usedPercent"":44,""resetsAt"":1700000000},""secondary"":{""windowDurationMins"":300,""usedPercent"":88,""resetsAt"":1999999999}}}}}",now);
        Ensure(w.Week.Left==56 && w.Five.Left==12 && w.Week.Expired(now) && !w.Five.Expired(now),"quota windows");
        var other=Quota.FromReply(@"{""result"":{""rateLimits"":{""limitId"":""other"",""primary"":{""windowDurationMins"":10080,""usedPercent"":4}}}}",now);
        Ensure(other==null,"other bucket");
        var miss=Quota.FromReply(@"{""result"":{""rateLimits"":{""limitId"":""codex"",""primary"":{""windowDurationMins"":10080,""usedPercent"":0}}}}",now);
        Ensure(miss.Week.Left==100 && miss.Five==null && !miss.Week.Reset.HasValue,"no invented data");
        var dir=Path.Combine(args[0],"case-"+Guid.NewGuid().ToString("N"));
        var a=Directory.CreateDirectory(Path.Combine(dir,"sessions")).FullName;
        var b=Directory.CreateDirectory(Path.Combine(dir,"archived_sessions")).FullName;
        string path=Path.Combine(a,"one.jsonl");
        var time=new DateTimeOffset(DateTime.Today.AddHours(2));
        string meta="{\"type\":\"session_meta\",\"payload\":{\"id\":\"one\"}}\n";
        File.WriteAllText(path,meta+E(time.AddHours(-6),5,5)+E(time.AddHours(-3),20,15)+E(time.AddHours(-3),20,15)+E(time.AddHours(-1),40,20));
        var test=new Reader(dir);
        var old=test.Scan(time);
        Ensure(old.Today.Tokens==20 && old.Days[5].Tokens==20 && old.FiveHours==35 && old.Repeats==1,"midnight + repeat + rolling");
        File.AppendAllText(path,E(time.AddMinutes(-20),45,5).TrimEnd('\n'));
        Ensure(test.Scan(time).Total==40,"incomplete line");
        File.AppendAllText(path,"\n"+E(time.AddMinutes(-18),4,4));
        Ensure(test.Scan(time).Total==49,"append and reset");
        File.WriteAllText(Path.Combine(a,"two.jsonl"),meta.Replace(@"""one""",@" ""two"",""parent_thread_id"":""one""")+E(time.AddMinutes(-19),45,5));
        Ensure(test.Scan(time).Total==49,"child replay");
        File.Move(path,Path.Combine(b,"one.jsonl"));
        Ensure(test.Scan(time).Total==49,"archive");
        File.WriteAllText(Path.Combine(a,"new.jsonl"),meta.Replace("one","another")+E(time.AddMinutes(-19),45,5));
        Ensure(test.Scan(time).Total==54,"different session");
        Ensure(test.Scan(time.AddDays(1)).Today.Tokens==0,"date change");
        Console.WriteLine("PASS windows, expiry, other bucket, missing, midnight, duplicate, rolling 5h, interrupted write, append, reset, sibling copy, archive, separate session, midnight rollover");
        return 0;
    }
}
