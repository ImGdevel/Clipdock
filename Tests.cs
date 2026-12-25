using System;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using System.IO;
using System.Linq;
internal class Tests {
    internal static int Run(string[] args) {
        try {
            AppBuilder.Configure<App>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions {UseHeadlessDrawing=false}).SetupWithoutStarting();
            var win=new Clipdock();
            win.Show();
            var id="TEST1234567";
            var url=Engine.Link("https://youtu.be/"+id+"?list=123");
            if(url!="https://www.youtube.com/watch?v="+id || Engine.Link("https://youtube.com.invalid/watch?v="+id)!=null)throw new Exception("URL validation");
            var item=Preview.Parse(new(){
                """{"id":"TEST1234567","title":"Clipdock","channel":"Clipdock","view_count":500,"duration":120,"upload_date":"20261225"}""",
                """[{"format_id":"140","ext":"m4a","acodec":"mp4a","vcodec":"none","filesize":12500},{"format_id":"137","ext":"mp4","width":1920,"height":1080,"acodec":"none","vcodec":"avc1","filesize":9000000},{"format_id":"401","ext":"mp4","width":3840,"height":2160,"acodec":"none","vcodec":"av01","fps":60,"tbr":5000}]"""
            },url);
            if(item.Options("mp4").First().Id!="401+140" || item.Options("avc").Single().Id!="137+140" || item.Options("webm").Count!=0)throw new Exception("Formats");
            var choices=item.Options("mp4");
            if(string.Join(",",choices)!="4K 60fps,1080p" || Media.Height(3840,1600)!=2160 || Media.Height(1080,1920)!=1080
                || Choice.Nearest(choices,0)!=0 || Choice.Nearest(choices,1440)!=1 || Choice.Nearest(choices,480)!=1
                || Choice.Nearest(item.Options("webm"),720)!=-1)throw new Exception("Quality");
            if(!Media.TrySection("","",120,out var part) || part!=null || !Media.TrySection("0:00","2:00",120,out part) || part!=null
                || !Media.TrySection("1:03.5","73.5",120,out part) || part!=(63.5,73.5) || !Media.TrySection("1:00","",120,out part) || part!=(60,double.PositiveInfinity)
                || Media.TrySection("1:30","1:00",120,out _) || Media.TrySection("2:00","",120,out _) || Media.TrySection("1:75","",120,out _)
                || Media.TrySection("-5","",120,out _) || Media.TrySection("a\"b","",120,out _) || !Media.TryTime("1:02:03",out var hms) || hms!=3723)throw new Exception("Section");
            if(!Clipdock.ReadResource("LICENSE").Contains("Clipdock contributors"))throw new Exception("MIT");
            if(args.Contains("--probe-test")) {
                var m=Media.Read(args.Last());
                if(m.Container!="MP4" || !m.Summary.Contains("1920") || m.Channel!="Clipdock" || m.Link!=url)throw new Exception("Metadata");
            }
            if(args.Contains("--screens")) {
                using(var bmp=win.CaptureRenderedFrame())bmp.Save("screen.png");
                win.ShowPreview(item);
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                using(var bmp=win.CaptureRenderedFrame())bmp.Save("preview.png");
            }
            win.Close();Console.WriteLine("OK "+Engine.Asset().name);return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
