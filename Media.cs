// SPDX-License-Identifier: MIT
#pragma warning disable CS0649 // JSON fields populated by System.Text.Json
using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Text;
internal static class Json {
    internal static readonly JsonSerializerOptions Options=new() { IncludeFields=true, NumberHandling=JsonNumberHandling.AllowReadingFromString };
    internal static T Parse<T>(string text) => JsonSerializer.Deserialize<T>(text,Options);
}

internal class Track {
    public string format_id,ext,vcodec,acodec;
    public int? width,height;
    public double? fps,filesize,filesize_approx,tbr;
    public JsonElement has_drm;
    internal double Bytes(double duration) {
        return filesize??filesize_approx??((tbr??0)*duration*125);
    }
    internal bool Usable {
        get { return Regex.IsMatch(format_id??"",@"\A[A-Za-z0-9_-]+\z") && (has_drm.ValueKind is JsonValueKind.Undefined or JsonValueKind.False or JsonValueKind.Null); }
    }
}
internal class Choice {
    public string Id,Label,Codec;
    public int Height;
    public double Bytes;
    // Options run from best to worst: take the best one within the wanted height, else the smallest.
    internal static int Nearest(List<Choice> items,int wanted) {
        if(wanted==0 || items.Count==0) return items.Count==0?-1:0;
        int i=items.FindIndex(c=>c.Height>0 && c.Height<=wanted);
        return i<0?items.Count-1:i;
    }
    public override string ToString() {return Label;}
}
internal class Preview {
    public string id,title,channel,uploader,upload_date,format_id;
    public long? view_count;
    public double? duration;
    internal Track[] tracks;
    internal static Preview Parse(List<string> lines,string link) {
        if(lines.Count!=2) throw new IOException("영상 정보를 받지 못했습니다. 라이브 방송과 공개 상태를 확인하세요.");
        var v=Json.Parse<Preview>(lines[0]);
        if(v.id!=link.Substring(link.Length-11)) throw new IOException("영상 ID가 일치하지 않습니다.");
        v.tracks=Json.Parse<Track[]>(lines[1]).Where(t=>t.Usable).Reverse().ToArray();
        v.channel=v.channel??v.uploader??"채널 정보 없음";
        DateTime date;
        v.upload_date=DateTime.TryParseExact(v.upload_date,"yyyyMMdd",CultureInfo.InvariantCulture,DateTimeStyles.None,out date)?date.ToString("yyyy.MM.dd"):"날짜 미상";
        return v;
    }
    // yt-dlp returns tracks ordered from least to most preferred by -S res,fps.
    internal List<Choice> Options(string mode) {
        bool mp4=mode=="mp4" || mode=="avc", webm=mode=="webm";
        var audio=tracks.FirstOrDefault(t=>t.vcodec=="none" && t.acodec!=null && t.acodec!="none"
            && (!mp4 || t.ext=="m4a") && (!webm || t.ext=="webm"));
        var options=new List<Choice>();
        var seen=new HashSet<string>();
        foreach(var t in tracks) {
            if(t.vcodec==null || t.vcodec=="none" || !(t.height>0 && t.width>0)) continue;
            if((mp4 && t.ext!="mp4") || (webm && t.ext!="webm") || (mode=="avc" && !t.vcodec.StartsWith("avc"))) continue;
            bool separate=t.acodec=="none";
            if(separate && audio==null) continue;
            int height=Media.Height(t.width.Value,t.height.Value);
            if(!seen.Add(Media.Quality(height))) continue;
            var videoBytes=t.Bytes(duration??0);
            var soundBytes=separate?audio.Bytes(duration??0):0;
            string fps=t.fps>30?" "+Math.Round(t.fps.Value)+"fps":"";
            options.Add(new Choice{Height=height,Bytes=videoBytes>0 && (!separate || soundBytes>0)?videoBytes+soundBytes:0,Id=t.format_id+(separate?"+"+audio.format_id:""),
                Codec=Media.Codec(t.vcodec)+" + "+Media.Codec(separate?audio.acodec:t.acodec),
                Label=Media.Quality(height)+fps});
        }
        return options;
    }
}
internal class Entry {
    public string File,Link,Title,Channel,Uploaded,Date,Summary;
    static string Location {get{return Path.Combine(Engine.Home,"history.json");}}
    internal static List<Entry> All() {
        if(!System.IO.File.Exists(Location)) return new List<Entry>();
        var items=Json.Parse<List<Entry>>(System.IO.File.ReadAllText(Location));
        return (items??new List<Entry>()).Where(x=>x!=null && !string.IsNullOrEmpty(x.File)).Take(100).ToList();
    }
    internal static void Clear() {System.IO.File.Delete(Location);}
    internal void Save() {
        Directory.CreateDirectory(Engine.Home);
        var items=All().Where(e=>!String.Equals(File,e.File,StringComparison.OrdinalIgnoreCase)).Take(99).ToList();
        items.Insert(0,this);
        string temp=Location+"."+Guid.NewGuid().ToString("N");
        try {
            System.IO.File.WriteAllText(temp,JsonSerializer.Serialize(items,Json.Options));
            if(System.IO.File.Exists(Location)) System.IO.File.Replace(temp,Location,null);
            else System.IO.File.Move(temp,Location);
        } finally {if(System.IO.File.Exists(temp)) System.IO.File.Delete(temp);}
    }
}
internal class Media {
    public string Summary,Video,Audio,Length,FileSize,Bitrate,Channel,Link,Title,Uploaded,Container,Color;
    internal static string Size(double n) {
        return n>=1e9?(n/1e9).ToString("0.##")+" GB":n>=1e6?(n/1e6).ToString("0.##")+" MB":(n/1e3).ToString("0.#")+" KB";
    }
    internal static string Time(double sec) {
        if(sec<=0 || sec>86400000) return "—";
        var t=TimeSpan.FromSeconds(Math.Round(sec));
        return (t.TotalHours>=1?((int)t.TotalHours)+":":"")+t.ToString(@"mm\:ss");
    }
    // Accepts "83", "1:23", "1:02:03" and fractions of a second.
    internal static bool TryTime(string text,out double seconds) {
        seconds=0;
        var parts=(text??"").Trim().Split(':');
        if(parts.Length>3) return false;
        for(int i=0;i<parts.Length;i++) {
            if(!double.TryParse(parts[i],i==parts.Length-1?NumberStyles.AllowDecimalPoint:NumberStyles.None,CultureInfo.InvariantCulture,out var n)
                || (i>0 && n>=60)) return false;
            seconds=seconds*60+n;
        }
        return true;
    }
    // Blank ends mean the start or end of the video. A null section is the whole video; false means invalid input.
    internal static bool TrySection(string start,string end,double duration,out (double From,double To)? section) {
        section=null;
        double from=0,to=double.PositiveInfinity;
        if(!string.IsNullOrWhiteSpace(start) && !TryTime(start,out from)) return false;
        if(!string.IsNullOrWhiteSpace(end) && !TryTime(end,out to)) return false;
        if(duration>0 && to>=Math.Floor(duration)) to=double.PositiveInfinity;
        if(from>=to || (duration>0 && from>=duration)) return false;
        if(from>0 || !double.IsInfinity(to)) section=(from,to);
        return true;
    }
    internal static string Dimensions(int w,int h) {
        int shortSide=Math.Min(w,h);
        return (shortSide>=4320?"8K  ·  ":shortSide>=2160?"4K  ·  ":"")+w+" × "+h;
    }
    // Cropped and vertical videos keep the name of their 16:9 equivalent, as YouTube labels them.
    internal static int Height(int w,int h) => Math.Max(Math.Min(w,h),(int)Math.Round(Math.Max(w,h)*9/16.0));
    internal static string Quality(int height) => height>=4320?"8K":height>=2160?"4K":height+"p";
    internal static string Codec(string code) {
        string c=(code??"—").Split('.')[0].ToUpperInvariant();
        switch(c) {case "AVC1":case "H264":return "H.264";case "AV01":return "AV1";case "MP4A":return "AAC";case "VP09":return "VP9";default:return c;}
    }
    public class Probe {
        public StreamInfo[] streams {get;set;}
        public FormatInfo format {get;set;}
    }
    public class StreamInfo {
        public string codec_type,codec_name,sample_rate,avg_frame_rate,r_frame_rate,color_transfer,pix_fmt,channel_layout;
        public int width,height,channels;
        public Dictionary<string,int> disposition;
        public SideData[] side_data_list;
    }
    public class SideData {public double rotation;}
    public class FormatInfo {
        public string duration,bit_rate;
        public Dictionary<string,string> tags;
    }
    static double Number(string s) {
        double d;
        return double.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out d) && d>0?d:0;
    }
    static double Rate(string s) {
        var p=(s??"").Split('/');
        return p.Length==2 && Number(p[1])>0?Number(p[0])/Number(p[1]):0;
    }
    internal static Media Read(string file) {
        if(!File.Exists(file)) throw new IOException("파일이 이동되었거나 삭제되었습니다.");
        string tool=Engine.Tool("ffprobe");
        if(tool==null) throw new IOException("FFprobe를 찾을 수 없습니다. FFmpeg를 설치하세요.");
        var args="-v error -protocol_whitelist file -show_entries stream=codec_type,codec_name,width,height,avg_frame_rate,r_frame_rate,sample_rate,channels,channel_layout,pix_fmt,color_transfer:stream_disposition=attached_pic:stream_side_data=rotation:format=duration,bit_rate:format_tags=title,artist,purl,comment,date -of json";
        using(var p=new Process()) {
            p.StartInfo=new ProcessStartInfo(tool){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,StandardOutputEncoding=Encoding.UTF8};
            foreach(string arg in args.Split(' ')) p.StartInfo.ArgumentList.Add(arg);
            p.StartInfo.ArgumentList.Add("-i");
            p.StartInfo.ArgumentList.Add(Path.GetFullPath(file));
            p.Start();
            var output=p.StandardOutput.ReadToEndAsync();
            if(!p.WaitForExit(15000)){p.Kill();throw new IOException("파일 분석 시간이 초과되었습니다.");}
            if(p.ExitCode!=0) throw new IOException("영상 정보를 읽을 수 없습니다.");
            var data=Json.Parse<Probe>(output.Result);
            var v=data.streams.FirstOrDefault(x=>x.codec_type=="video" && (x.disposition==null || !x.disposition.ContainsKey("attached_pic") || x.disposition["attached_pic"]==0));
            if(v==null) throw new IOException("영상 트랙이 없는 파일입니다.");
            var a=data.streams.FirstOrDefault(x=>x.codec_type=="audio");
            if(v.side_data_list?.Any(d=>Math.Abs(d.rotation)%180==90)==true) (v.width,v.height)=(v.height,v.width);
            double fps=Rate(v.avg_frame_rate);
            if(fps==0) fps=Rate(v.r_frame_rate);
            var f=data.format;
            var tags=new Dictionary<string,string>(f.tags??new Dictionary<string,string>(),StringComparer.OrdinalIgnoreCase);
            Func<string,string> tag=k=>tags.ContainsKey(k)?tags[k]:null;
            string id=Regex.Match(Path.GetFileNameWithoutExtension(file),@"\[([\w-]{11})\](?: \(\d+\))?$").Groups[1].Value;
            var link=Engine.Link(tag("purl")??"")??Engine.Link(tag("comment")??"")??Engine.Link("youtu.be/"+id);
            double rate=Number(f.bit_rate);
            string color=v.color_transfer=="smpte2084"?"HDR (PQ)":v.color_transfer=="arib-std-b67"?"HDR (HLG)":v.color_transfer=="bt709"?"SDR (BT.709)":v.color_transfer??"—";
            return new Media {Summary=Dimensions(v.width,v.height),Video=Codec(v.codec_name)+(fps>0?"  ·  "+fps.ToString("0.###")+" fps":""),
                Audio=a==null?"음성 없음":Codec(a.codec_name)+"  ·  "+(Number(a.sample_rate)/1000).ToString("0.##")+" kHz  ·  "+a.channels+"채널",
                Color=color+"  ·  "+v.pix_fmt,Length=Time(Number(f.duration)),FileSize=Size(new FileInfo(file).Length),
                Bitrate=rate>0?(rate/1e6).ToString("0.###")+" Mbps":"—",Container=Path.GetExtension(file).TrimStart('.').ToUpperInvariant(),
                Channel=tag("artist"),Title=tag("title"),Uploaded=tag("date"),Link=link};
        }
    }
}
