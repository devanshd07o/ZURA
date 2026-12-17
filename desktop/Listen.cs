using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Text.RegularExpressions;

sealed partial class Bar {
    CancellationTokenSource live;
    Phrases phrases;
    readonly Queue<byte[]> queue=new Queue<byte[]>();
    bool voiceConsent,busy;
    long lastBuffer,lastSpeech;
    int sent;
    bool Quick{get{return Find<CheckBox>("Quick").IsChecked==true;}}
    string Endpoint{get{return Vendor=="Groq"?"Groq (api.groq.com)":Vendor=="Grok"?"Grok (api.x.ai)":"Gemini (generativelanguage.googleapis.com)";}}
    bool KeyReady(){
        string k=key.Password.Trim();
        if(k.Length==0){RequireKey();return false;}
        string expected=k.StartsWith("xai-")?"Grok":k.StartsWith("gsk_")?"Groq":k.StartsWith("AIza")?"Gemini":null;
        if(expected!=null&&Vendor!=expected || !Regex.IsMatch(k,@"\A[!-~]{8,512}\z")){
            RequireKey();Status(expected!=null?"Select "+expected+" and paste its key again. Nothing sent.":"Check API key format. Nothing sent.");return false;
        }
        return true;
    }
    void ToggleVoice(){
        if(capture!=null){PollVoice(true);return;}
        if(live!=null){Stop();return;}
        if(job!=null)return;
        Fold(true);SwitchPage(0);Silence();face.StopDemo();
        if(!KeyReady())return;
        if(!voiceConsent){
            if(!Review("Start voice with "+Vendor+"?",Endpoint+"\n\nAudio is sent after each pause. Nearby voices can trigger commands. Provider charges may apply. Click again to stop. Esc cancels pending audio.\n\nListen + open lets spoken requests open supported sites and apps immediately. Review first asks before each launch. This choice lasts until you change settings or quit.",false,true,"Listen + open",true)){
                Status("Mic off. Nothing sent.");return;
            }
            voiceConsent=true;
        }
        try{
            capture=new Voice();phrases=new Phrases();live=new CancellationTokenSource();
            Recording(true);Badge("Mic on");lastBuffer=lastSpeech=0;sent=0;
            Find<TextBlock>("MicText").Text="Listening";
            Status(Vendor+"  ·  Speak, then pause. Click face to stop.");
            timer=Stopwatch.StartNew();tick.Start();
        }catch(Exception err){AbortVoice();Status(err is InvalidOperationException?err.Message:"Cannot open microphone. Check Windows input settings.");}
    }
    void Enqueue(byte[] pcm){
        if(pcm==null)return;
        if(queue.Count>=4 || sent>=40){Array.Clear(pcm,0,pcm.Length);throw new InvalidOperationException("Voice limit reached. Mic stopped. Try shorter commands.");}
        sent++;queue.Enqueue(pcm);
    }
    void PollVoice(bool finish){
        if(capture==null)return;
        try{
            long now=timer.ElapsedMilliseconds;
            finish=finish||now>=600000||now-lastSpeech>=90000;
            foreach(var block in capture.Read(finish)){
                lastBuffer=now;Enqueue(phrases.Push(block));if(phrases.Level>=135)lastSpeech=now;
            }
            if(now-lastBuffer>3000)throw new InvalidOperationException("No mic data. Check Windows input device.");
            Find<TextBlock>("MicText").Text=phrases.Level>=135?"Hearing you":"Listening";
            Badge((Quick?"Hands-free ":"Review ")+timer.Elapsed.ToString(@"m\:ss"));
            if(finish){
                Enqueue(phrases.Flush());ReleaseMic();Badge("Mic off");
                if(sent==0)Status("No speech detected. Check Windows input level.");
                else if(busy||queue.Count>0)Status("Finishing transcription…");
            }
            PumpVoice();
        }catch(Exception e){AbortVoice();Status(e is InvalidOperationException?e.Message:"Audio input failed. Mic off.");}
    }
    void ReleaseMic(){
        tick.Stop();
        if(capture!=null){capture.Dispose();capture=null;}
        if(phrases!=null){phrases.Dispose();phrases=null;}
        face.Listening=false;
        Find<Grid>("Meters").Visibility=Visibility.Collapsed;
        Find<FrameworkElement>("StopIcon").Visibility=Visibility.Collapsed;
        Find<FrameworkElement>("MicIcon").Visibility=Visibility.Visible;
        B("Mic").Background=Ink("#FF9D58");UpdateWaves();
    }
    void AbortVoice(){
        if(live==null && capture==null)return;
        var old=live;live=null;busy=false;
        ReleaseMic();
        if(old!=null){old.Cancel();old.Dispose();}
        while(queue.Count!=0){var b=queue.Dequeue();Array.Clear(b,0,b.Length);}
        face.Thinking=false;Recording(false);Status("Mic off. Pending audio discarded.");
    }
    async void PumpVoice(){
        if(busy||live==null)return;
        var session=live;
        busy=true;
        try{
            while(queue.Count>0 && live==session){
                var audio=queue.Dequeue();string command;
                face.Thinking=true;Status(Vendor+"  ·  Transcribing…");
                try{command=await Online.Send(Vendor,key.Password.Trim(),"",null,audio,session.Token);}
                finally{Array.Clear(audio,0,audio.Length);}
                if(live!=session||closing)return;
                face.Thinking=false;
                if(command.Length>1000)throw new InvalidDataException("Transcript too long. Try a shorter phrase.");
                Heard(command);
            }
        }catch(Exception e){
            if(live==session){AbortVoice();Status(e is InvalidDataException?e.Message:e is OperationCanceledException?"Speech timed out. Mic off.":"Speech request failed. Check your connection. Mic off.");}
        }finally{
            if(live==session){
                busy=false;face.Thinking=false;
                if(capture==null){live=null;session.Dispose();Recording(false);}
            }
        }
    }
    Func<Step,string> launchApproved = step=>step.Execute((a,b)=>true);
    void CheckVoiceRouting(){
        var calls=new List<string>();
        launchApproved=s=>{calls.Add(s.Details);return "";};
        var list=Find<StackPanel>("VoiceTasks");
        Find<CheckBox>("Quick").IsChecked=true;
        Heard("Hello Open YouTube");
        Heard("Hello Open Chat GPT");
        if(Site.Exe("Chrome")!=null)Heard("Can you please open Chrome for me?");
        Heard("Open YouTube, open ChatGPT.");
        int n=Site.Exe("Chrome")==null?4:5;
        if(list.Children.Count!=0||calls.Count!=n||!calls[0].StartsWith("https://www.youtube.com/")||!calls[n-1].StartsWith("https://chatgpt.com/"))throw new Exception("Speech dispatch mismatch");
        Heard("Open YouTube, delete all files.");
        Find<CheckBox>("Quick").IsChecked=false;
        Heard("Hello Open YouTube");
        if(list.Children.Count!=2||calls.Count!=n)throw new Exception("Approval boundary failed");
    }
    void Heard(string text){
        var plain=text.Trim().TrimEnd('.','!','।','?');
        var step=Step.Parse(plain);
        var batch=OpenBatch.Parse(plain);
        if(Quick&&batch!=null){
            Status(batch.Run(launchApproved));face.Cheer();return;
        }
        if(step!=null&&step.Title=="Calculate locally"){
            Status(plain+" = "+step.Execute((a,b)=>true));face.Cheer();return;
        }
        var list=Find<StackPanel>("VoiceTasks");
        var row=new DockPanel{Margin=new Thickness(0,4,0,0)};
        var discard=new Button{Content="×",Width=34,Padding=new Thickness(0)};
        var review=new Button{Content=batch==null?"Review":"Open…",Margin=new Thickness(5,0,4,0)};
        foreach(var b in new[]{discard,review}){DockPanel.SetDock(b,Dock.Right);row.Children.Add(b);}
        row.Children.Add(new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center});
        discard.Click+=delegate{list.Children.Remove(row);};
        review.Click+=delegate{
            if(job!=null)return;
            if(live!=null)AbortVoice();
            if(image!=null){Status("Remove your attached image before acting.");return;}
            if(question.Text.Length!=0&&question.Text!=text&&!Review("Replace draft?",text,false,true))return;
            question.Text=text;list.Children.Remove(row);DispatchTask(text);
        };
        list.Children.Add(row);Status(batch!=null?"Review mode. Click Open… to confirm.":"Needs review. Click Review to choose a target.");
        if(list.Children.Count>=10){AbortVoice();Status("Mic off. Review or clear the pending tasks.");}
    }
}