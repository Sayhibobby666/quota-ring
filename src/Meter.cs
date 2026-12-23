using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Map = System.Collections.Generic.Dictionary<string,object>;

internal static class Fields {
    public static Map Json(string s) { return new JavaScriptSerializer().DeserializeObject(s) as Map; }
    public static object Get(this Map data, params string[] names) {
        object val;
        if(data!=null) foreach(var name in names) if(data.TryGetValue(name,out val) && val!=null) return val;
        return null;
    }
    public static Map Obj(this Map data,params string[] keys) { return data.Get(keys) as Map; }
    public static long Num(this Map data,params string[] names) {
        long n;
        return Int64.TryParse(Convert.ToString(data.Get(names),CultureInfo.InvariantCulture),out n)?n:-1;
    }
}

internal sealed class WindowLimit {
    public double Left;
    public DateTimeOffset? Reset;
    public bool Expired(DateTimeOffset now) { return Reset.HasValue && Reset.Value<=now; }
    public string Percent {
        get { return Left>0 && Left<0.1 ? "<0.1%" : Left.ToString("0.#",CultureInfo.InvariantCulture)+"%"; }
    }
}

internal sealed class Quota {
    public DateTimeOffset At;
    public bool Direct;
    public WindowLimit Five,Week;
    public static Quota Parse(Map limits,DateTimeOffset at,bool direct) {
        if(limits==null) return null;
        var bucket=limits.Get("limit_id","limitId") as string;
        if(!String.IsNullOrEmpty(bucket) && bucket!="codex") return null;
        var q=new Quota { At=at, Direct=direct };
        foreach(var key in new[]{"primary","secondary"}) {
            var w=limits.Obj(key);
            var mins=w.Num("window_minutes","windowDurationMins");
            double pct;
            if((mins!=300 && mins!=10080) || !Double.TryParse(Convert.ToString(w.Get("used_percent","usedPercent"),CultureInfo.InvariantCulture),
                NumberStyles.Float,CultureInfo.InvariantCulture,out pct) || Double.IsNaN(pct) || pct<0 || pct>100) continue;
            var limit=new WindowLimit { Left=100-pct };
            var epoch=w.Num("resets_at","resetsAt");
            if(epoch>0 && epoch<253402300800L) limit.Reset=DateTimeOffset.FromUnixTimeSeconds(epoch).ToLocalTime();
            if(mins==300) q.Five=limit;
            else q.Week=limit;
        }
        return q.Week!=null || q.Five!=null ? q : null;
    }
    public static Quota FromReply(string json,DateTimeOffset now) {
        if(String.IsNullOrEmpty(json)) return null;
        var result=Fields.Json(json).Obj("result");
        var limits=result.Obj("rateLimitsByLimitId").Obj("codex") ?? result.Obj("rateLimits");
        return Parse(limits,now,true);
    }
    public static Quota Latest(Quota a,Quota b) {
        return b!=null && (a==null || b.At>a.At || (b.At==a.At && b.Direct)) ? b : a;
    }
}

internal class Sample {
    public DateTimeOffset At;
    public long Tokens,Input,Cached,Output;
    public string Fingerprint;
}
internal class Day {
    public DateTime Date;
    public long Tokens,Input,Cached,Output;
    public int N;
    public void Add(Sample s) {
        Tokens+=s.Tokens; Input+=s.Input; Output+=s.Output; Cached+=s.Cached; ++N;
    }
}
internal class Report {
    public Day[] Days;
    public long FiveHours;
    public DateTimeOffset Now;
    public Quota Local;
    public int Errors,Files,Repeats;
    public Day Today {get { return Days[6]; }}
    public long Total {get {return Days.Sum(d=>d.Tokens);}}
    public Report(DateTimeOffset now) {
        Now=now;
        Days=Enumerable.Range(0,7).Select(i=>new Day {Date=now.LocalDateTime.Date.AddDays(i-6)}).ToArray();
    }
}

// Inspect a bounded prefix for event headers. Only token_count records are deserialized.
// No conversation text, global Codex state or login credentials are written to disk.
internal sealed class FileData {
    public long Offset,Length,LastTotal=-1;
    public DateTime Write,Creation;
    public Quota Quota;
    public int Errors,Repeats;
    public readonly List<Sample> Rows=new List<Sample>();
    private string family;
    private bool meta;
    // Match type fields, not the word "token_count" in a user message.
    private static readonly Regex SessionHeader=new Regex(@"[,{]\s*""type""\s*:\s*""session_meta""");
    private static readonly Regex EventHeader=new Regex(@"[,{]\s*""type""\s*:\s*""event_msg""");
    private static readonly Regex UsageHeader=new Regex(@"[,{]\s*""type""\s*:\s*""token_count""");
    private static readonly Regex MetaField=new Regex("\"(parent_thread_id|forked_from_id|id|session_id)\"\\s*:\\s*\"([a-zA-Z0-9_-]{1,128})\"",RegexOptions.CultureInvariant);
    public FileData(FileInfo f) {
        family=f.Name; Creation=f.CreationTimeUtc; Write=f.LastWriteTimeUtc;
    }
    private void ParseLine(byte[] prefix,int count,bool oversize,DateTimeOffset? stop) {
        if(count==0) return;
        var start=Encoding.UTF8.GetString(prefix,0,Math.Min(count,250));
        if(!meta && SessionHeader.IsMatch(start)) {
            meta=true;
            var header=Encoding.UTF8.GetString(prefix,0,Math.Min(4096,count));
            var attrs=new Dictionary<string,string>();
            foreach(Match m in MetaField.Matches(header)) {
                string key=m.Groups[1].Value;
                if(!attrs.ContainsKey(key)) attrs.Add(key,m.Groups[2].Value);
            }
            foreach(string k in new[]{"parent_thread_id","forked_from_id","id","session_id"})
                if(attrs.ContainsKey(k)) {family=attrs[k]; break;}
            return;
        }
        if(!start.Contains("\"token_count\"") || !EventHeader.IsMatch(start) || !UsageHeader.IsMatch(start)) return;
        if(oversize) { Errors++;return; }
        try {
            var evt=Fields.Json(Encoding.UTF8.GetString(prefix,0,count).TrimStart('\ufeff'));
            var p=evt.Obj("payload");
            if((string)evt.Get("type")!="event_msg" || (string)p.Get("type")!="token_count") return;
            DateTimeOffset when;
            if(!DateTimeOffset.TryParse(evt.Get("timestamp") as string,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out when)) {Errors++;return;}
            if(stop.HasValue && when>stop.Value) return;
            Quota=Quota.Latest(Quota,Quota.Parse(p.Obj("rate_limits"),when,false));
            var info=p.Obj("info");
            var last=info.Obj("last_token_usage");
            var agg=info.Obj("total_token_usage");
            long total=agg.Num("total_tokens"),tokens=last.Num("total_tokens");
            if(total>=0 && total==LastTotal) {++Repeats;return;}
            if(tokens<0 && total>LastTotal && LastTotal>=0) tokens=total-LastTotal;
            if(total>=0) LastTotal=total;
            if(tokens<=0) return;
            long input=Math.Max(0,last.Num("input_tokens")), cache=Math.Max(0,last.Num("cached_input_tokens"));
            long output=Math.Max(0,last.Num("output_tokens"));
            // A review subthread can start with a sibling's last complete usage event.
            // Deduplicate only within that thread family, never by token count alone.
            var key=String.Join("|",family,total>=0?total:when.UtcTicks,tokens,input,cache,output,
                last.Num("reasoning_output_tokens"),last.Num("cache_write_input_tokens"),
                agg.Num("input_tokens"),agg.Num("cached_input_tokens"),agg.Num("output_tokens"),
                agg.Num("reasoning_output_tokens"),agg.Num("cache_write_input_tokens"));
            Rows.Add(new Sample{At=when,Tokens=tokens,Input=input,Cached=cache,Output=output,Fingerprint=key});
        } catch (ArgumentException) {Errors++;} catch (InvalidOperationException) {Errors++;}
          catch (InvalidCastException) {Errors++;} catch(FormatException) {Errors++;}
          catch (OverflowException) {Errors++;}
    }
    public void Append(FileInfo f,byte[] buf,byte[] line,DateTimeOffset? stop) {
        long end=f.Length;
        using(var stream=new FileStream(f.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete,65536,FileOptions.SequentialScan)) {
            stream.Position=Offset;
            int filled=0;
            bool over=false;
            while(stream.Position<end) {
                long pos=stream.Position;
                int got=stream.Read(buf,0,(int)Math.Min(end-pos,buf.Length));
                if(got<=0) break;
                int from=0;
                while(from<got) {
                    int nl=Array.IndexOf<byte>(buf,10,from,got-from);
                    int bytes=(nl<0?got:nl)-from;
                    int keep=Math.Min(bytes,line.Length-filled);
                    if(keep>0) Buffer.BlockCopy(buf,from,line,filled,keep);
                    if(keep<bytes) over=true;
                    filled+=keep;
                    if(nl<0) break;
                    ParseLine(line,filled,over,stop);
                    Offset=pos+nl+1;
                    filled=0;over=false;from=nl+1;
                }
            }
            // A concurrent writer may still be finishing the last JSON line.
            Length=end; Write=f.LastWriteTimeUtc;
        }
    }
}

internal sealed class Reader {
    private readonly string root;
    private readonly Dictionary<string,FileData> files=new Dictionary<string,FileData>(StringComparer.OrdinalIgnoreCase);
    private readonly byte[] buffer=new byte[131072], line=new byte[32768];
    private List<Sample> unique=new List<Sample>();
    private int duplicates;
    private bool changed;
    private readonly DateTimeOffset? until;
    public Reader(string path,DateTimeOffset? cutoff=null) {root=path;until=cutoff;}
    public static string DefaultHome {
        get { var p=Environment.GetEnvironmentVariable("CODEX_HOME");
              return String.IsNullOrWhiteSpace(p) ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex") : p; }
    }
    private void Refresh(FileInfo info,DateTimeOffset now) {
        FileData d;
        if(!files.TryGetValue(info.FullName,out d) || info.Length<d.Length || d.Creation!=info.CreationTimeUtc ||
           (d.Length==info.Length && d.Write!=info.LastWriteTimeUtc)) {
            d=new FileData(info);files[info.FullName]=d;changed=true;
        }
        if(info.Length!=d.Length) {
            changed=true;
            // Ignore invalid future records before they can mask newer snapshots.
            d.Append(info,buffer,line,until ?? now.AddMinutes(1));
        }
    }
    // Skip directory junctions and file symlinks instead of following them
    // into unrelated folders or looping over the same set of files.
    private static IEnumerable<FileInfo> Logs(DirectoryInfo root) {
        var pending=new Stack<DirectoryInfo>();
        pending.Push(root);
        while(pending.Count>0) {
            var dir=pending.Pop();
            if((dir.Attributes & FileAttributes.ReparsePoint)!=0) continue;
            foreach(var f in dir.EnumerateFiles("*.jsonl",SearchOption.TopDirectoryOnly))
                if((f.Attributes & FileAttributes.ReparsePoint)==0) yield return f;
            foreach(var subdir in dir.EnumerateDirectories()) pending.Push(subdir);
        }
    }
    public Report Scan(DateTimeOffset now) {
        try {return Collect(now);}
        finally {
            // Buffers may briefly hold entire chunks of mixed-content logs.
            // Retain only usage vectors, file offsets and quota snapshots.
            Array.Clear(buffer,0,buffer.Length);
            Array.Clear(line,0,line.Length);
        }
    }
    private Report Collect(DateTimeOffset now) {
        var report=new Report(now);
        var active=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool failed=false;
        foreach(string folder in new[]{"sessions","archived_sessions"}) {
            var dir=new DirectoryInfo(Path.Combine(root,folder));
            if(!dir.Exists) {if(folder=="sessions") report.Errors++;continue;}
            try {
                foreach(var f in Logs(dir)) {
                    try {
                        if(f.LastWriteTime<report.Days[0].Date.AddDays(-1)) continue;
                        active.Add(f.FullName);
                        Refresh(f,now);
                    } catch(IOException) { report.Errors++; } catch(UnauthorizedAccessException) {report.Errors++;}
                }
            } catch(IOException) {report.Errors++;failed=true;} catch(UnauthorizedAccessException) {report.Errors++;failed=true;}
        }
        if(!failed) foreach(var name in files.Keys.Where(k=>!active.Contains(k)).ToList()) { files.Remove(name);changed=true; }
        report.Files=files.Count;
        if(changed) {
            var keys=new HashSet<string>(StringComparer.Ordinal);
            unique=new List<Sample>();
            duplicates=0;
            foreach(var s in files.Values.SelectMany(f=>f.Rows).OrderBy(x=>x.At)) {
                if(keys.Add(s.Fingerprint)) unique.Add(s);
                else ++duplicates;
            }
            changed=false;
        }
        foreach(var file in files.Values) {
            report.Local=Quota.Latest(report.Local,file.Quota);
            report.Errors+=file.Errors;report.Repeats+=file.Repeats;
        }
        report.Repeats+=duplicates;
        var start=now.AddHours(-5);
        foreach(var sample in unique) {
            if(sample.At>now) continue;
            var i=(sample.At.LocalDateTime.Date-report.Days[0].Date).Days;
            if(i>=0 && i<7) report.Days[i].Add(sample);
            if(sample.At>=start) report.FiveHours+=sample.Tokens;
        }
        return report;
    }
}
