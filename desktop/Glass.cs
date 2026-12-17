using System;
using System.Windows.Input;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

sealed partial class Bar {
    bool expanded,testing;
    int motion;
    int page;
    readonly DispatcherTimer waveTimer=new DispatcherTimer(DispatcherPriority.Background);
    readonly Rectangle[] bars=new Rectangle[44];
    static Brush Ink(string text){var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(text));b.Freeze();return b;}
    bool Animate{get{return !testing && w.IsLoaded && SystemParameters.ClientAreaAnimation;}}
    static DoubleAnimation Tween(double from,double to,int ms,bool spring=false){
        return new DoubleAnimation(from,to,TimeSpan.FromMilliseconds(ms)){
            EasingFunction=spring?(IEasingFunction)new BackEase{Amplitude=.33,EasingMode=EasingMode.EaseOut}:new CubicEase{EasingMode=EasingMode.EaseOut}};
    }
    void Reveal(FrameworkElement e,bool open,bool zoom,Action after){
        if(!Animate){e.Opacity=open?1:0;if(after!=null)after();return;}
        var shape=new TransformGroup();
        var scale=new ScaleTransform();var shift=new TranslateTransform();
        shape.Children.Add(scale);shape.Children.Add(shift);
        e.RenderTransformOrigin=new Point(.5,0);e.RenderTransform=shape;
        double small=zoom?.88:.98;
        int duration=open?(zoom?295:205):185;
        scale.BeginAnimation(ScaleTransform.ScaleXProperty,open&&zoom?(AnimationTimeline)Spring(.77,1.035,.985,1,395):Tween(open?small:1,open?1:small,duration,open));
        scale.BeginAnimation(ScaleTransform.ScaleYProperty,open&&zoom?(AnimationTimeline)Spring(.5,.966,1.028,1,395):Tween(open?small:1,open?1:.6,duration,open));
        shift.BeginAnimation(TranslateTransform.YProperty,Tween(open?(zoom?-13:6):0,open?0:-12,duration,open));
        var fade=Tween(open?0:1,open?1:0,open?180:135);
        if(after!=null)fade.Completed+=delegate{after();};
        e.BeginAnimation(UIElement.OpacityProperty,fade);
    }
    void SwitchPage(int index){
        page=index;
        var panels=new[]{"MainPage","Prefs","Examples"};
        for(int i=0;i<panels.Length;i++){
            var item=Find<StackPanel>(panels[i]);bool show=i==index;
            if(show&&item.Visibility!=Visibility.Visible)Reveal(item,true,false,null);
            item.Visibility=show?Visibility.Visible:Visibility.Collapsed;
        }
        B("Help").Background=Ink(index==2?"#2FF6BB8C":"#00000000");
        B("SideSettings").Background=Ink(index==1?"#694029":"#FC222120");
        Find<StackPanel>("Result").Visibility=index==0?Visibility.Visible:Visibility.Collapsed;
        Find<ScrollViewer>("Viewport").ScrollToHome();
        if(index==0 && expanded)question.Focus();
    }
    void Fold(bool open){
        if(open==expanded)return;
        expanded=open;
        if(!open)face.StopDemo();
        SetStage(open?2:0);
        Find<Grid>("Bridge").Visibility=Visibility.Collapsed;
        int version=++motion;
        var panel=Find<Border>("Panel");
        panel.IsHitTestVisible=open;
        if(open){
            panel.Visibility=Visibility.Visible;
            SwitchPage(0);
            Reveal(panel,true,true,null);
        }else{
            Reveal(panel,false,true,delegate{
                if(version!=motion)return;
                panel.Visibility=Visibility.Collapsed;SwitchPage(0);
            });
        }
        Tip("Toggle","Start listening","Click again to stop. Right-click for typed commands.");
        UpdateWaves();
    }
    static Border Bubble(string title,string desc){
        var body=new StackPanel{MaxWidth=225};
        body.Children.Add(new TextBlock{Text=title,Foreground=Ink("#FFFCF6"),FontSize=13,FontWeight=FontWeights.SemiBold});
        body.Children.Add(new TextBlock{Text=desc,Foreground=Ink("#C9C4BC"),FontSize=12,TextWrapping=TextWrapping.Wrap,LineHeight=17,Margin=new Thickness(0,4,0,0)});
        return new Border{CornerRadius=new CornerRadius(13),Background=Ink("#FD22211F"),BorderBrush=Ink("#50EDE2D4"),BorderThickness=new Thickness(1),Padding=new Thickness(14,10,14,11),Child=body};
    }
    void Tip(string id,string title,string desc){
        var item=Find<FrameworkElement>(id);
        var tip=new ToolTip{Placement=PlacementMode.Bottom,PlacementTarget=item,VerticalOffset=7,Content=Bubble(title,desc),Focusable=false,HasDropShadow=false,OverridesDefaultStyle=true};
        var root=new FrameworkElementFactory(typeof(ContentPresenter));
        root.SetValue(ContentPresenter.ContentSourceProperty,"Content");
        tip.Template=new ControlTemplate(typeof(ToolTip)){VisualTree=root};
        tip.Opened+=delegate{if(Animate)Reveal((Border)tip.Content,true,false,null);};
        if(id=="Toggle"){tip.Placement=PlacementMode.Right;tip.HorizontalOffset=74;}
        ToolTipService.SetInitialShowDelay(item,id=="Toggle"?1200:420);
        ToolTipService.SetShowDuration(item,5500);
        item.ToolTip=tip;
        System.Windows.Automation.AutomationProperties.SetHelpText(item,desc);
    }
    void InitMotion(){
        SetupDock();
        Tip("Toggle","Start listening","Click again to stop. Right-click for typed commands.");
        B("Toggle").PreviewMouseRightButtonUp+=delegate(object sender,MouseButtonEventArgs e){e.Handled=true;if(live==null&&job==null){Fold(true);SwitchPage(0);}};
        Tip("Minimize","Collapse","Return to the top bar. Your draft stays in memory.");
        Tip("Help","Try a command","Choose an example. Nothing runs until you approve it.");
        Tip("Quit","Quit AeroCue","Close the app and clear your session key.");
        Tip("LoadKey","Use an environment variable","Read your selected provider's key once, after approval.");
        B("LoadKey").Click+=delegate{
            string variable=Vendor=="Grok"?"XAI_API_KEY":Vendor=="Groq"?"GROQ_API_KEY":"GEMINI_API_KEY";
            if(!Review("Use "+variable+"?","Read this Windows environment variable for "+Vendor+" in this session. No data goes online until you approve a request. A paid key may incur charges.",false,true))return;
            try{
                string value=Environment.GetEnvironmentVariable(variable);
                if(String.IsNullOrWhiteSpace(value))value=Environment.GetEnvironmentVariable(variable,EnvironmentVariableTarget.User);
                if(String.IsNullOrWhiteSpace(value)||value.Length>512){Status("No usable "+variable+" found. Paste your key instead.");return;}
                key.Password=value.Trim();Status("Key loaded. No request sent.");
            }catch{Status("Key unavailable. Paste a session key instead.");}
        };
        Tip("Forget","Forget key","Remove the current API key from this session.");
        Tip("Snip","Snip","Select a screen area, then return here and choose Paste image.");
        Tip("Preview","Inspect image","Check your image before sharing it.");
        Tip("Clear","Clear draft","Remove the text, attached image and answer. Keep your session key.");
        Tip("Do","Review action","Check one supported command before allowing it to run.");
        Tip("Ask","Ask AI","Review the question and optional image before sharing with your provider.");
        Tip("Mic","Voice input","Click to start, click again to finish.");
        Tip("Speak","Windows voice","Play or stop the reply on this PC.");
        Tip("Save","Save a copy","Review the text and new file name in Documents.");
        AttachStyle(false);
        B("Help").Click+=delegate{SwitchPage(page==2?0:2);};
        B("Minimize").Click+=delegate{Fold(false);};
        B("Back").Click+=delegate{SwitchPage(0);};
        B("Done").Click+=delegate{
            if(key.SecurePassword.Length>0&&!KeyReady())return;
            SwitchPage(0);Status(key.SecurePassword.Length>0?"Click the face to speak  ·  Mic off":"Local commands ready");
        };
        B("Forget").Click+=delegate{key.Clear();Status("Key cleared.");};
        foreach(string example in new[]{"CalcExample","NoteExample","FolderExample","HindiExample"}){
            var button=B(example);
            button.Click+=delegate{
                if(question.Text.Trim().Length>0||image!=null){
                    if(!Review("Replace your draft?","Use this example instead of your current text and attachment? Nothing will run.",false,true))return;
                }
                question.Text=button.Content.ToString();ClearImage();SwitchPage(0);
                question.CaretIndex=question.Text.Length;Status("Choose Review action to continue.");
            };
        }
        var canvas=Find<Canvas>("Waves");
        for(int n=0;n<bars.Length;n++){
            int j=n%22;
            var line=new Rectangle{Width=2.9,Height=40,RadiusX=2,RadiusY=20,
                Fill=Ink(n<22?"#FFA764":"#FF9658"),Opacity=.21+.75*j/21,
                RenderTransformOrigin=new Point(.5,.5),RenderTransform=new ScaleTransform()};
            double x=3+j*5.8;
            Canvas.SetLeft(line,n<22?x:347-x);Canvas.SetTop(line,20);
            canvas.Children.Add(line);bars[n]=line;
        }
        waveTimer.Interval=TimeSpan.FromMilliseconds(50);
        waveTimer.Tick+=delegate{PaintWave((DateTime.UtcNow.Ticks%1000000000)/10000000.0);};
        B("Mic").MouseEnter+=delegate{UpdateWaves();};
        B("Mic").MouseLeave+=delegate{UpdateWaves();};
        question.GotKeyboardFocus+=delegate{Find<Border>("Composer").BorderBrush=Ink("#A3988270");};
        question.LostKeyboardFocus+=delegate{Find<Border>("Composer").BorderBrush=Ink("#6657524D");};
        w.Closed+=delegate{waveTimer.Stop();};
        PaintWave(0);
    }
    void AttachStyle(bool attached){
        var line=Find<Path>("AttachIcon");
        line.Data=Geometry.Parse(attached?"M1 1 L17 17 M1 17 L17 1":"M2,0 H16 Q18,0 18,2 V16 Q18,18 16,18 H2 Q0,18 0,16 V2 Q0,0 2,0 M3,18 L12,9 Q13,8 14,9 L18,13 M8,6 A2,2 0 1 1 4,6 A2,2 0 1 1 8,6");
        B("Attach").Foreground=Ink(attached?"#FFB581":"#CDCAC5");
        Tip("Attach",attached?"Remove image":"Paste image",attached?"Detach this screenshot.":"Attach an image from your clipboard for review.");
    }
    void UpdateWaves(){
        if(expanded&&Animate&&capture!=null)waveTimer.Start();
        else{waveTimer.Stop();PaintWave(0);}
    }
    void PaintWave(double t){
        for(int n=0;n<bars.Length;n++){
            int j=n%22;
            double x=j/21.0,drift=t*(capture==null?4:8);
            double a=Math.Sin(j*.92+(n<22?0:1.2)+drift),b=Math.Sin(j*.49-drift*.6);
            double size=(3+Math.Pow(x,.78)*(5+18*a*a+10*b*b))*(capture==null?1:1.28);
            ((ScaleTransform)bars[n].RenderTransform).ScaleY=size/40;
        }
    }
}