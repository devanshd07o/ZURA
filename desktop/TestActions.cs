using System;
using System.IO;
class TestActions {
    static void Expect(bool ok){if(!ok)throw new InvalidOperationException("Action test failed");}
    static int Main(string[] args){
        foreach(string text in new[]{"open notepad","Calculator kholo","पेंट खोलो","New note: demo","Copy: hello","Search: weather","Calculate: 2+3"}){
            int approvals=0;
            var step=Step.Parse(text);Expect(step!=null);
            Expect(step.Execute(delegate(string title,string detail){approvals++;return false;}).StartsWith("Cancelled"));
            Expect(approvals==1);
        }
        foreach(string text in new[]{"open notepad and run cmd","shell","Open https://example.com","delete all","open cmd","Open Paint\nopen calculator","Calculate: 1+2; shutdown",""}){
            Expect(Step.Parse(text)==null);
        }
        Expect(Step.Parse("Calculate: 12 * 25").Execute((a,b)=>true)=="300");
        foreach(string t in new[]{"YouTube khol do","यूट्यूब खोल दो।","Chrome me YouTube kholo","open YouTube in Brave","YouTube क्रोम में खोलो","Open GitHub","Gmail kholo"}){
            var site=Site.Match(t);Expect(site!=null&&site.ExplicitOpen);
            Expect(site.BrowserStep(null).Execute((a,b)=>false).StartsWith("Cancelled"));
        }
        Expect(Site.Match("Open Youtube in Chrome").Browser=="Chrome");
        Expect(Site.Match("Open YouTube with my work account").NeedsChoice);
        foreach(string t in new[]{"Open YouTube and delete","YouTube\nopen Paint","Open youtube.com.evil","Chrome --private YouTube","open powershell"})Expect(Site.Match(t)==null);
        using(var speech=new Phrases()){
            int phrases=0;
            for(int n=0;n<100;n++){
                var block=new byte[1600];
                if(n>=10&&n<19||n>=47&&n<61)for(int j=1;j<block.Length;j+=2)block[j]=5;
                if(speech.Push(block)!=null)phrases++;
            }
            Expect(phrases==2&&speech.Flush()==null);
            for(int i=0;i<6;i++){var block=new byte[1600];for(int j=1;j<block.Length;j+=2)block[j]=5;speech.Push(block);}
            Expect(speech.Flush()!=null);
        }
        Console.WriteLine("PASS sites, browser selection, opt-out, 2 speech segments + final click flush");
        foreach(string request in new[]{"Open YouTube, open ChatGPT.","open YouTube open chat GPT","Open YouTube and ChatGPT","ओपन यूट्यूब, ओपन चैट जीपीटी।","YouTube aur ChatGPT khol do","Open YouTube. Open ChatGPT.","Open YouTube, and then open ChatGPT!"}){
            var pair=OpenBatch.Parse(request);
            Expect(pair!=null&&pair.Items.Count==2);
            int n=0;
            string result=pair.Run(s=>{Expect(s.Details.StartsWith(n++==0?"https://www.youtube.com/":"https://chatgpt.com/"));return "";});
            Expect(n==2&&result.Contains("ChatGPT requested"));
        }
        foreach(string bad in new[]{"Open YouTube and run cmd","Open YouTube, delete files","YouTube","YouTube, ChatGPT","Open YouTube and search: secrets","Open YouTube in my work profile","do not open YouTube","Open YouTube, open https://evil.invalid"})
            Expect(OpenBatch.Parse(bad)==null);
        Console.WriteLine("PASS 7 two-site variants in order, 8 full-batch refusals");
        foreach(string request in new[]{"Hello Open YouTube","Hello Open Chat GPT","Hello, open Chat GPT.","Can you please open Chrome for me?","Hey AeroCue, open Google Chrome"}){
            OpenBatch item=OpenBatch.Parse(request);
            if(request.Contains("Chrome")&&Site.Exe("Chrome")==null){Expect(item==null);continue;}
            Expect(item!=null&&item.Items.Count==1);
            string expected=request.Contains("Chrome")?"chrome.exe":request.Contains("YouTube")?"https://www.youtube.com/":"https://chatgpt.com/";
            Expect(item.Items[0].Details.Contains(expected));
            Expect(item.Items[0].Execute((a,b)=>false).StartsWith("Cancelled"));
        }
        Console.WriteLine("PASS screenshot transcripts; Chrome detected = "+(Site.Exe("Chrome")!=null));
        string file=Path.Combine(args[0],"scratch-"+Guid.NewGuid().ToString("N")+".txt");
        Step.WriteNote(file,"नमस्ते");
        try{Step.WriteNote(file,"replace");return 2;}catch(IOException){}
        Expect(File.ReadAllText(file)=="नमस्ते");
        Console.WriteLine("PASS 7 cancellations, 8 rejects, calculation, UTF-8 only-create file");
        return 0;
    }
}
