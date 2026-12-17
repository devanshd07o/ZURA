using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Diagnostics;

sealed class Site {
    public string Name,Browser,Url;
    public bool NeedsChoice,ExplicitOpen;
    static readonly string[][] sites={
        new[]{"YouTube","https://www.youtube.com/","you tube","यूट्यूब","यू ट्यूब"},
        new[]{"YouTube Music","https://music.youtube.com/","यूट्यूब म्यूजिक"},
        new[]{"Google","https://www.google.com/","गूगल"},
        new[]{"Gmail","https://mail.google.com/","जीमेल","जी मेल"},
        new[]{"Google Drive","https://drive.google.com/","drive","गूगल ड्राइव"},
        new[]{"Google Maps","https://maps.google.com/","maps","मैप्स"},
        new[]{"Google Calendar","https://calendar.google.com/","calendar"},
        new[]{"Google Docs","https://docs.google.com/","docs"},
        new[]{"GitHub","https://github.com/","git hub","गिटहब"},
        new[]{"WhatsApp","https://web.whatsapp.com/","whatsapp web","व्हाट्सएप"},
        new[]{"Spotify","https://open.spotify.com/","स्पॉटिफाई"},
        new[]{"ChatGPT","https://chatgpt.com/","chat gpt","चैटजीपीटी","चैट जीपीटी","चैट जी पी टी","chat g p t","chat-gpt","chat g.p.t"}
    };
    public static readonly string[] Names={"Chrome","Brave","Edge","Firefox","Opera"};
    static readonly string[] files={@"Google\Chrome\Application\chrome.exe",@"BraveSoftware\Brave-Browser\Application\brave.exe",@"Microsoft\Edge\Application\msedge.exe",@"Mozilla Firefox\firefox.exe",@"Opera\opera.exe"};
    public static string Exe(string browser){
        int index=Array.IndexOf(Names,browser);
        if(index<0)return null;
        string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        foreach(var root in new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),local,Path.Combine(local,"Programs")}){
            if(!Path.IsPathRooted(root))continue;
            string path=Path.Combine(root,files[index]);if(File.Exists(path))return path;
        }
        return null;
    }
    public static Site Match(string raw){
        if(String.IsNullOrWhiteSpace(raw)||raw.Length>180||Regex.IsMatch(raw,@"[\p{Cc}\p{Cf}]"))return null;
        string t=Regex.Replace(raw.Trim().TrimEnd('.','।','!').ToLowerInvariant(),@"\s+"," ");
        t=Regex.Replace(t,@"^(?:please |प्लीज |ज़रा |जरा )","");
        string bare=Regex.Replace(t,@"^(?:open|launch|start|ओपन) | (?:khol do|kholo|kholna|open karo|खोल दो|खोलो|ओपन करो|खोल देना)$","");
        bool directed=bare!=t;t=bare;
        const string browser="(chrome|brave|edge|opera|firefox|क्रोम|ब्रेव|एज|फायरफॉक्स)";
        var b=Regex.Match(t,"^"+browser+" (?:me|mein|में|par|पर|pe|से) | (?:in|on|with) "+browser+"$| "+browser+" (?:me|mein|में|par|पर|pe|से)$");
        string chosen=null;
        if(b.Success){
            for(int i=1;i<=3;i++)if(b.Groups[i].Success)chosen=b.Groups[i].Value;
            chosen=chosen.Replace("क्रोम","chrome").Replace("ब्रेव","brave").Replace("एज","edge").Replace("फायरफॉक्स","firefox");
            chosen=Array.Find(Names,x=>x.ToLowerInvariant()==chosen);
            t=t.Remove(b.Index,b.Length);
        }
        string site=Regex.Replace(t,@"^(?:(?:work|personal|second|दूसरे) (?:account|profile|अकाउंट) (?:se|से|में|mein|me) |windows search (?:se|से|mein|में) )| (?:with|in|on) (?:my )?(?:work|personal|second) (?:profile|account)$","");
        foreach(var row in sites)for(int i=0;i<row.Length;i++){
            if(i==1||row[i].ToLowerInvariant()!=site)continue;
            return new Site{Name=row[0],Url=row[1],Browser=chosen,NeedsChoice=site!=t,ExplicitOpen=directed};
        }
        return null;
    }
    public Step BrowserStep(string browser){
        string exe=browser==null?null:Exe(browser);
        if(browser!=null&&exe==null)return null;
        string url=Url;
        return new Step("Open website",url+"\n"+(exe??"Windows default browser")+"\nChoose your account inside the browser.",delegate{
            var info=exe==null?new ProcessStartInfo(url){UseShellExecute=true}:new ProcessStartInfo(exe,url){UseShellExecute=false};
            Process.Start(info);return Name+" requested in "+(browser??"default browser")+".";
        });
    }
}
