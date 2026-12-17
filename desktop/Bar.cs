using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

sealed partial class Bar {
    static readonly string home=AppDomain.CurrentDomain.BaseDirectory;
    readonly Window w;
    readonly TextBox question,reply;
    readonly PasswordBox key;
    readonly ComboBox provider;
    readonly Image preview;
    readonly DispatcherTimer tick=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(60)};
    Voice capture;
    Stopwatch timer;
    System.Threading.CancellationTokenSource job;
    bool closing;
    byte[] image;
    T Find<T>(string id) where T:class {return (T)w.FindName(id);}
    Button B(string id){return Find<Button>(id);}
    string Vendor{get{return ((ComboBoxItem)provider.SelectedItem).Content.ToString();}}
    void Status(string message){Find<TextBlock>("Status").Text=message;}
    void Badge(string message){Find<TextBlock>("Badge").Text=message;Find<System.Windows.Shapes.Ellipse>("StateDot").Fill=Ink(capture!=null?"#FF7964":job!=null?"#FFAD63":"#FFA663");UpdateWaves();}
    void Locate(){
        Rect area=SystemParameters.WorkArea;
        Find<ScrollViewer>("Viewport").MaxHeight=Math.Max(120,area.Height-205);
        w.Left=area.Left+(area.Width-w.ActualWidth)/2;
        w.Top=area.Top;
    }
    Bar(){
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Bar.xaml"))
            w=(Window)XamlReader.Load(stream);
        question=Find<TextBox>("Question");reply=Find<TextBox>("Reply");key=Find<PasswordBox>("Key");
        provider=Find<ComboBox>("Provider");preview=Find<Image>("Preview");
        InitAppearance();
        w.SizeChanged+=delegate{Locate();};
        w.Loaded+=delegate{Locate();};
        B("Quit").Click+=delegate{w.Close();};
        w.Closed+=delegate{closing=true;Stop();key.Clear();};
        w.PreviewKeyDown+=delegate(object s,KeyEventArgs e){if(e.Key==Key.Escape){
            if(provider.IsDropDownOpen||voices.IsDropDownOpen){provider.IsDropDownOpen=voices.IsDropDownOpen=false;}
            else if(live!=null||job!=null||speaker!=null)Stop();
            else if(page!=0)SwitchPage(0);else Fold(false);
            e.Handled=true;
        }};
        B("Toggle").Click+=delegate{ToggleVoice();};
        B("Clear").Click+=delegate{question.Clear();Find<StackPanel>("VoiceTasks").Children.Clear();ClearImage();ShowReply("");Status("Draft cleared.");};
        B("Save").Click+=delegate{Execute(Step.Note(reply.Text));};
        B("Do").Click+=delegate{
            if(image!=null){Status("Remove the image first. Local actions only use your typed or reviewed words.");return;}
            DispatchTask(question.Text);
        };
        B("Ask").Click+=async delegate{await Cloud(null);};
        B("Mic").Click+=delegate{ToggleVoice();};
        B("Discard").Click+=delegate{Stop();};
        B("Stop").Click+=delegate{Stop();};
        tick.Tick+=delegate{PollVoice(false);};
        provider.SelectionChanged+=delegate{if(provider.SelectedItem==null)return;Find<TextBlock>("KeyHint").Text="Paste your "+Vendor+" API key";key.Clear();ClearImage();ShowReply("");Status("Provider changed. Key and image cleared. Review your text.");};
        B("Attach").Click+=delegate{if(image!=null)ClearImage();else Attach();};
        preview.MouseLeftButtonUp+=delegate{Review("Attached image","Local preview. Nothing sent.",true,false);};
        B("Snip").Click+=delegate{
            if(!Review("Open Windows Snipping Tool","Select the region yourself. Windows may save a copy or sync your clipboard. Use Paste image afterwards. Nothing is sent by AeroCue.",false,true))return;
            try{ClearImage();Fold(false);Process.Start(new ProcessStartInfo("ms-screenclip:"){UseShellExecute=true});Status("After selecting a region, choose Paste image.");}
            catch{Fold(true);Status("Use Win + Shift + S, then Paste image.");}
        };
    }
    void ShowReply(string text){
        Silence();reply.Text=text;reply.ScrollToHome();
        reply.Visibility=Find<Grid>("ReplyActions").Visibility=text==""?Visibility.Collapsed:Visibility.Visible;
    }
    void ClearImage(){image=null;preview.Source=null;AttachStyle(false);}
    void Attach(){
        try{
            var src=Clipboard.GetImage();
            if(src==null){Status("No image in clipboard. Use Snip first.");return;}
            if((long)src.PixelWidth*src.PixelHeight>40000000){Status("Please select a smaller image.");return;}
            double scale=Math.Min(1,1600.0/Math.Max(src.PixelWidth,src.PixelHeight));
            BitmapSource input=scale<1?(BitmapSource)new TransformedBitmap(src,new ScaleTransform(scale,scale)):src;
            var encoder=new JpegBitmapEncoder{QualityLevel=84};encoder.Frames.Add(BitmapFrame.Create(input));
            using(var ms=new MemoryStream()){
                encoder.Save(ms);
                if(ms.Length>3500000){Status("Please select a smaller image.");return;}
                ms.Position=0;
                var bitmap=BitmapFrame.Create(ms,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
                image=ms.ToArray();preview.Source=bitmap;
            }
            AttachStyle(true);Status("Image attached locally. Click it to inspect.");
        }catch{ClearImage();Status("Cannot load that image. Copy a smaller screenshot and retry.");}
    }
    bool Review(string title,string text,bool showImage,bool decision,string yes="Allow once",bool voiceOptions=false){
        var dialog=new Window{Title=title,Owner=w,WindowStartupLocation=WindowStartupLocation.CenterScreen,
          Width=Math.Min(showImage?650:450,SystemParameters.WorkArea.Width-20),SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,Topmost=true,
          WindowStyle=WindowStyle.None,AllowsTransparency=true,ShowInTaskbar=false,Background=Brushes.Transparent,Foreground=Brushes.White,FontFamily=w.FontFamily,FontSize=15};
        dialog.Resources=w.Resources;
        if(w.Opacity==0){dialog.Opacity=0;dialog.ShowInTaskbar=false;}
        var content=new StackPanel{Margin=new Thickness(20)};
        var card=new Border{CornerRadius=new CornerRadius(24),BorderBrush=(Brush)w.FindResource("Rim"),BorderThickness=new Thickness(1),Background=(Brush)w.FindResource("Surface"),Child=content};
        dialog.Content=card;
        content.Children.Add(new TextBlock{Text=decision?"AEROCUE    /    PERMISSION":"AEROCUE    /    PREVIEW",FontSize=11,FontWeight=FontWeights.SemiBold,Foreground=Ink("#FFAF69"),Margin=new Thickness(0,0,0,9)});
        content.Children.Add(new TextBlock{Text=title,TextWrapping=TextWrapping.Wrap,FontSize=20,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,12)});
        if(showImage && preview.Source!=null)content.Children.Add(new Image{Source=preview.Source,MaxHeight=SystemParameters.WorkArea.Height*.34,Stretch=Stretch.Uniform});
        content.Children.Add(new TextBox{Text=text,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=SystemParameters.WorkArea.Height*.29,Margin=new Thickness(0,10,0,16),Background=Brushes.Transparent,BorderThickness=new Thickness(0),Foreground=Brushes.White});
        var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
        content.Children.Add(buttons);
        var cancel=new Button{Content=decision?"Cancel":"Close",Padding=new Thickness(18,7,18,7),IsCancel=true,IsDefault=true};
        buttons.Children.Add(cancel);dialog.Loaded+=delegate{cancel.Focus();Reveal(content,true,false,null);};
        if(voiceOptions){
            var manual=new Button{Content="Review first",Margin=new Thickness(8,0,0,0),Padding=new Thickness(10,7,10,7)};
            buttons.Children.Add(manual);manual.Click+=delegate{Find<CheckBox>("Quick").IsChecked=false;dialog.DialogResult=true;};
        }
        if(decision){
            var ok=new Button{Content=yes,Foreground=Ink("#2C211A"),Background=(Brush)w.FindResource("Pearl"),Padding=new Thickness(18,7,18,7),Margin=new Thickness(10,0,0,0)};
            buttons.Children.Add(ok);ok.Click+=delegate{if(voiceOptions)Find<CheckBox>("Quick").IsChecked=true;dialog.DialogResult=true;};
        }
        return dialog.ShowDialog()==true;
    }
    void Execute(Step step){
        if(step==null){Status("Choose ? to see supported commands.");return;}
        try{
            string outcome=step.Execute((title,details)=>Review(title,details,false,true));
            Status(outcome);
            if(!outcome.StartsWith("Cancelled"))face.Cheer();
        }
        catch{Status("Action could not be completed. Check the target before retrying.");}
    }
    void Recording(bool active){
        face.Listening=active;Find<Grid>("Meters").Visibility=active?Visibility.Visible:Visibility.Collapsed;
        Tip("Mic",active?"Stop listening":"Voice input",active?"Finish this phrase and turn off the mic. Esc discards pending audio.":"Click to speak. Click again to turn off.");
        Find<FrameworkElement>("StopIcon").Visibility=active?Visibility.Visible:Visibility.Collapsed;
        Find<FrameworkElement>("MicIcon").Visibility=active?Visibility.Collapsed:Visibility.Visible;
        B("Mic").Background=Ink(active?"#FF665D":"#FF9D58");
        B("SideSettings").IsEnabled=B("Help").IsEnabled=B("Minimize").IsEnabled=B("Speak").IsEnabled=!active;
        B("Discard").Visibility=active?Visibility.Visible:Visibility.Collapsed;
        foreach(string id in new[]{"Ask","Do","Clear","Attach","Snip","Save"})B(id).IsEnabled=!active;
        question.IsEnabled=provider.IsEnabled=key.IsEnabled=preview.IsEnabled=!active;
        Tip("Toggle",active?"Stop listening":"Start listening","Click the face or microphone to toggle voice.");
        if(!active){tick.Stop();Badge("Ready");}
    }
    void Stop(){
        AbortVoice();Silence();face.StopDemo();if(job!=null)job.Cancel();
    }
    async Task Cloud(byte[] unused){
        if(job!=null||live!=null)return;
        if(!KeyReady())return;
        if(Vendor=="Grok"){Status("Grok is set up for speech only. Choose Groq or Gemini for Ask AI.");return;}
        string prompt=question.Text.Trim();
        if(prompt.Length==0){Status("Type your question first.");return;}
        string payload=(image!=null?"This image and your question":"Your question only")+"\n\n"+prompt;
        if(!Review("Send once to "+Endpoint+"?","Your key authenticates this request. Provider charges may apply.\n\n"+payload,image!=null,true)){
            Status("Cancelled. Nothing sent.");return;
        }
        Silence();
        var share=image;
        ClearImage();
        var running=new System.Threading.CancellationTokenSource();job=running;
        Find<StackPanel>("Inputs").IsEnabled=B("Mic").IsEnabled=B("Toggle").IsEnabled=B("SideSettings").IsEnabled=B("Help").IsEnabled=B("Minimize").IsEnabled=B("Speak").IsEnabled=B("Save").IsEnabled=false;
        B("Stop").Visibility=Visibility.Visible;Badge("Thinking");face.Thinking=true;
        Status("Waiting for "+Vendor+". Esc stops waiting. Sent data cannot be recalled.");
        try{
            string answer=await Online.Send(Vendor,key.Password.Trim(),prompt,share,null,running.Token);
            if(closing||running.IsCancellationRequested){Status("Cancelled.");return;}
            face.Cheer();
            ShowReply(answer);Status("Cloud reply. No action taken.");
 
        }catch(OperationCanceledException){Status(running.IsCancellationRequested?"Cancelled.":"Timed out. No automatic retry.");}
        catch(InvalidDataException err){Status(err.Message);}
        catch{Status("Request failed. Check connection and input. No retry.");}
        finally{
            job=null;running.Dispose();face.Thinking=false;
            if(!closing){
                Find<StackPanel>("Inputs").IsEnabled=B("Mic").IsEnabled=B("Toggle").IsEnabled=B("SideSettings").IsEnabled=B("Help").IsEnabled=B("Minimize").IsEnabled=B("Speak").IsEnabled=B("Save").IsEnabled=true;
                B("Stop").Visibility=Visibility.Collapsed;Badge("Ready");
            }
        }
    }
    void TestRender(string target,bool open){
        Fold(open);
        var view=(FrameworkElement)w.Content;
        view.Measure(new Size(999,1200));view.Arrange(new Rect(view.DesiredSize));view.UpdateLayout();
        var bmp=new RenderTargetBitmap((int)Math.Ceiling(view.ActualWidth*2),(int)Math.Ceiling((!open&&stage==0?24:view.ActualHeight)*2),192,192,PixelFormats.Pbgra32);
        var drawing=new DrawingVisual();
        using(var dc=drawing.RenderOpen()){dc.DrawRectangle(new VisualBrush(view){Stretch=Stretch.None,AlignmentX=AlignmentX.Center,AlignmentY=AlignmentY.Center},null,new Rect(0,0,bmp.Width,bmp.Height));}
        bmp.Render(drawing);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
        using(var file=File.Create(target))png.Save(file);
    }
    [STAThread]static int Main(string[] args){
        try{
            AppContext.SetSwitch("Switch.System.Net.DontEnableSchUseStrongCrypto",false);
            AppContext.SetSwitch("Switch.System.Net.DontEnableSystemDefaultTlsVersions",false);
            if(args.Length==1&&args[0]=="--engine-check"){CheckEngine();return 0;}
            if(args.Length==1 && args[0]=="--mic-format"){Console.WriteLine("WinMM 16 kHz mono query: "+Voice.Probe());return 0;}
            var app=new Application();var bar=new Bar();bar.testing=args.Length>0 && args[0]!="--idle-check";
            if(args.Length==1 && args[0]=="--motion-check"){
                bar.testing=false;
                bar.w.ShowActivated=false;bar.w.ShowInTaskbar=false;bar.w.Opacity=0;
                bool running=false;
                bar.w.ContentRendered+=async delegate{
                    if(running)return;running=true;
                    try{
                        await bar.MotionCheck();
                        app.Shutdown(0);
                    }catch(Exception e){Console.Error.WriteLine(e);app.Shutdown(13);}
                };
                return app.Run(bar.w);
            }
            if(args.Length==1 && args[0]=="--speech-check"){CheckSpeech();return 0;}
            if(args.Length==1 && args[0]=="--idle-check"){
                bar.w.ShowActivated=false;bar.w.ShowInTaskbar=false;
                bar.w.ContentRendered+=async delegate{
                    await Task.Delay(2100);
                    using(var p=Process.GetCurrentProcess()){
                        var cpu=p.TotalProcessorTime;
                        var elapsed=Stopwatch.StartNew();
                        await Task.Delay(10000);
                        p.Refresh();
                        Console.WriteLine("Elapsed {0:F1}s | Process CPU {1:F2}% total machine | {2:F1} MB working set | {3:F1} MB private bytes | {4} logical processors",
                            elapsed.Elapsed.TotalSeconds,(p.TotalProcessorTime-cpu).TotalSeconds*100/elapsed.Elapsed.TotalSeconds/Environment.ProcessorCount,
                            p.WorkingSet64/1000000.0,p.PrivateMemorySize64/1000000.0,Environment.ProcessorCount);
                    }
                    app.Shutdown(0);
                };
                return app.Run(bar.w);
            }
            if(args.Length==1 && args[0]=="--ui-check"){
                bar.w.ShowActivated=false;bar.w.ShowInTaskbar=false;bar.w.Opacity=0;
                bar.w.ContentRendered+=delegate{
                    int status=0;
                    try{
                        if(bar.stage!=0)status=9;
                        bar.SetStage(1);bar.SetStage(2);bar.SetStage(0);
                        foreach(bool open in new[]{false,true,false}){
                            bar.Fold(open);bar.w.UpdateLayout();bar.Locate();if(bar.stage!=(open?2:0))status=10;
                            Rect area=SystemParameters.WorkArea;
                            if(Math.Abs(bar.w.Left+bar.w.ActualWidth/2-area.Left-area.Width/2)>1||
                               Math.Abs(bar.w.Top-area.Top)>1||bar.job!=null||bar.capture!=null||bar.image!=null||bar.key.Password.Length!=0)status=4;
                        }
                        bar.Fold(true);bar.SwitchPage(2);bar.Preferences(true);
                        bar.provider.IsDropDownOpen=true;bar.provider.SelectedIndex=1;
                        bar.provider.IsDropDownOpen=false;
                        bar.voices.IsDropDownOpen=true;bar.voices.IsDropDownOpen=false;
                        if(bar.Vendor!="Gemini" || bar.job!=null || bar.capture!=null)status=6;
                        bar.w.Dispatcher.BeginInvoke(new Action(delegate{
                            foreach(Window d in bar.w.OwnedWindows){d.DialogResult=false;break;}
                        }));
                        if(bar.Review("UI check","Cancel",false,true))status=7;
                        bar.CheckVoiceRouting();
                    }catch(Exception err){Console.Error.WriteLine(err);status=5;}
                    app.Shutdown(status);
                };
                return app.Run(bar.w);
            }
            if(args.Length==2 && args[0]=="--gesture-frames"){
                bar.Find<Grid>("Bridge").Background=Brushes.Transparent;
                bar.SetStage(2);
                for(int i=0;i<220;i++){
                    bar.face.Gesture(i/25.0);bar.TestRender(Path.Combine(args[1],i.ToString("000")+".png"),false);
                }
                return 0;
            }
            if(args.Length==2 && args[0]=="--test-render"){
                bar.Find<Grid>("Bridge").Background=Brushes.Transparent;
                bar.TestRender(Path.Combine(args[1],"closed.png"),false);
                bar.SetStage(1);bar.TestRender(Path.Combine(args[1],"character.png"),false);
                bar.SetStage(2);bar.TestRender(Path.Combine(args[1],"controls.png"),false);
                bar.TestRender(Path.Combine(args[1],"expanded.png"),true);
                bar.SwitchPage(2);bar.TestRender(Path.Combine(args[1],"help.png"),true);bar.face.Pose(.105,.82,-8,0);
                bar.Preferences(true);bar.TestRender(Path.Combine(args[1],"prefs.png"),true);return 0;
            }
            if(args.Length!=0)return 2;
            bool first;
            using(var signal=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,@"Local\AeroCue_Lite_02_Open",out first)){
                if(!first){signal.Set();return 0;}
                var watch=System.Threading.ThreadPool.RegisterWaitForSingleObject(signal,delegate(object s,bool timedOut){
                    if(!bar.closing)bar.w.Dispatcher.BeginInvoke(new Action(delegate{
                        if(!bar.closing && bar.w.IsEnabled){bar.Fold(true);bar.w.Activate();}
                    }));
                },null,-1,false);
                try{return app.Run(bar.w);}finally{watch.Unregister(null);}
            }
        }catch(Exception ex){
            if(args.Length==0)MessageBox.Show("AeroCue could not start. "+ex.GetType().Name);
            else Console.Error.WriteLine(ex.ToString());
            return 1;
        }
    }
}