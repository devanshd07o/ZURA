using System;
using System.Text;
using System.IO;
class TestOnline{
    static void Assert(bool valid){if(!valid)throw new Exception("Check failed");}
    static int Main(){
        int count=0;
        foreach(string name in new[]{"Groq","Gemini"}){
            foreach(string kind in new[]{"voice","text","vision"}){
                bool voice=kind=="voice",image=kind=="vision";
                byte[] pcm=voice?new byte[32000]:null;
                var jpg=image?new byte[]{255,216,255,217}:null;
                using(var req=Online.Build(name,"mock-key","my question",jpg,pcm)){
                    string body=Encoding.UTF8.GetString(req.Content.ReadAsByteArrayAsync().Result);
                    Assert(req.RequestUri.Scheme=="https" && req.RequestUri.Host==(name=="Groq"?"api.groq.com":"generativelanguage.googleapis.com"));
                    Assert(!body.Contains("mock-key")&&!req.RequestUri.ToString().Contains("mock-key"));
                    Assert(body.Contains("my question")!=voice);
                    Assert(body.Contains("image/jpeg")==image);
                    Assert(body.Contains("audio/wav")==voice);
                    string reply=name=="Gemini"?"{\"candidates\":[{\"content\":{\"parts\":[{\"thought\":true,\"text\":\"private\"},{\"text\":\"नमस्ते\"}]}}]}":
                    voice?"{\"text\":\"नमस्ते\"}":"{\"choices\":[{\"message\":{\"content\":\"नमस्ते\"}}]}";
                    Assert(Online.Parse(name,voice,reply)=="नमस्ते");count++;
                }
            }
        }
        using(var req=Online.Build("Grok","mock-key","",null,new byte[32000])){
            Assert(req.RequestUri.ToString()=="https://api.x.ai/v1/stt");
            Assert(Online.Parse("Grok",true,"{\"text\":\"Test\"}")=="Test");
            count++;
        }
        for(int i=0;i<5;i++){
            try{using(var req=Online.Build(i==0?"Other":"Gemini",i==1?"":"key",i==2?"":"test",i==3?new byte[1]:null,i==3||i==4?new byte[i==4?9999:10000]:null)){return 2;}}
            catch(ArgumentException){}
        }
        Assert(Online.Error(429).Contains("No retry"));
        Console.WriteLine("PASS "+count+" simulated request/response pairs, 5 rejected inputs, 429 handling. No network.");return 0;
    }
}
