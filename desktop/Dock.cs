using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

sealed partial class Bar {
    // 0: resting handle, 1: companion, 2: companion and controls.
    // The open panel pins stage 2. Hover never invokes an action.
    int stage,stageVersion;
    bool waitForLeave;
    readonly DispatcherTimer hideDelay=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(325)};
    readonly DispatcherTimer wingsDelay=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(325)};
    void SetupDock(){
        var dock=Find<Grid>("Dock");
        B("Rest").MouseEnter+=delegate{
            if(!waitForLeave && !expanded && stage==0)SetStage(1);
        };
        B("Rest").MouseLeave+=delegate{waitForLeave=false;};
        B("Rest").Click+=delegate{if(!expanded)Fold(true);};
        B("Toggle").MouseEnter+=delegate{if(stage==1&&!testing)wingsDelay.Start();};
        B("Toggle").MouseLeave+=delegate{wingsDelay.Stop();};
        dock.MouseEnter+=delegate{hideDelay.Stop();};
        dock.MouseLeave+=delegate{
            waitForLeave=false;
            if(stage>0 && !expanded && !testing)hideDelay.Start();
        };
        wingsDelay.Tick+=delegate{
            wingsDelay.Stop();if(stage==1 && B("Toggle").IsMouseOver)SetStage(2);
        };
        hideDelay.Tick+=delegate{
            hideDelay.Stop();
            if(!expanded&&!dock.IsMouseOver)SetStage(0);
        };
        Tip("SideSettings","Settings","Choose the cloud provider and Windows voice.");
        B("SideSettings").Click+=delegate{Fold(true);SwitchPage(page==1?0:1);};
        w.Closed+=delegate{wingsDelay.Stop();hideDelay.Stop();};
    }
    static DoubleAnimationUsingKeyFrames Spring(double start,double peak,double settle,double end,int ms){
        var a=new DoubleAnimationUsingKeyFrames{Duration=TimeSpan.FromMilliseconds(ms)};
        a.KeyFrames.Add(new LinearDoubleKeyFrame(start,KeyTime.FromTimeSpan(TimeSpan.Zero)));
        double[] y={peak,settle,end},f={.48,.74,1};
        for(int i=0;i<3;i++)
            a.KeyFrames.Add(new SplineDoubleKeyFrame(y[i],KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ms*f[i])),new KeySpline(.24,.67,.32,1)));
        return a;
    }
    void Pop(FrameworkElement e,bool show,int direction,int version){
        e.IsHitTestVisible=show;
        if(!Animate){
            e.Visibility=show?Visibility.Visible:Visibility.Collapsed;e.Opacity=show?1:0;
            return;
        }
        if(!show && e.Visibility!=Visibility.Visible)return;
        e.Visibility=Visibility.Visible;
        var trans=new TransformGroup();
        var scale=new ScaleTransform();var offset=new TranslateTransform();
        trans.Children.Add(scale);trans.Children.Add(offset);
        e.RenderTransformOrigin=new Point(.5,.5);e.RenderTransform=trans;
        bool handle=e==B("Rest");
        int time=show?(handle?310:440):185;
        var fade=Tween(show?0:Math.Max(.01,e.Opacity),show?1:0,show?155:172);
        if(!show)fade.Completed+=delegate{if(version==stageVersion&&!e.IsHitTestVisible)e.Visibility=Visibility.Collapsed;};
        e.BeginAnimation(UIElement.OpacityProperty,fade);
        if(show){
            scale.BeginAnimation(ScaleTransform.ScaleXProperty,Spring(handle?.49:.62,1.105,.957,1,time));
            scale.BeginAnimation(ScaleTransform.ScaleYProperty,Spring(.36,.913,1.06,1,time));
            if(direction==0&&!handle)offset.BeginAnimation(TranslateTransform.YProperty,Spring(-42,5,-1.7,0,time));
            if(direction!=0)offset.BeginAnimation(TranslateTransform.XProperty,Spring(-55*direction,6*direction,-2*direction,0,time));
        }else{
            scale.BeginAnimation(ScaleTransform.ScaleXProperty,Spring(1,1.075,.77,.47,time));
            scale.BeginAnimation(ScaleTransform.ScaleYProperty,Spring(1,.84,.70,.15,time));
            offset.BeginAnimation(TranslateTransform.YProperty,Tween(0,handle?8:-38,time));
            if(direction!=0)offset.BeginAnimation(TranslateTransform.XProperty,Tween(0,-44*direction,time));
        }
    }
    async System.Threading.Tasks.Task MotionCheck(){
        if(stage!=0 || expanded)throw new Exception("Startup state");
        SetStage(1);await System.Threading.Tasks.Task.Delay(490);
        if(Find<Grid>("Head").Visibility!=Visibility.Visible)throw new Exception("No character");
        SetStage(2);await System.Threading.Tasks.Task.Delay(490);
        if(!B("Mic").IsVisible || !B("SideSettings").IsVisible)throw new Exception("No controls");
        face.Thinking=true;
        await System.Threading.Tasks.Task.Delay(665);
        face.Thinking=false;
        await System.Threading.Tasks.Task.Delay(260);
        Fold(true);await System.Threading.Tasks.Task.Delay(450);
        if(!Find<Border>("Panel").IsVisible)throw new Exception("No panel");
        var tip=(ToolTip)B("Snip").ToolTip;tip.Opacity=0;tip.IsOpen=true;await System.Threading.Tasks.Task.Delay(200);
        tip.IsOpen=false;
        Fold(false);await System.Threading.Tasks.Task.Delay(410);
        if(Find<Border>("Panel").IsVisible||!B("Rest").IsVisible||stage!=0||job!=null||capture!=null)throw new Exception("Failure to reset");
    }
    void SetStage(int next){
        if(next==stage)return;
        int old=stage,version=++stageVersion;stage=next;
        wingsDelay.Stop();hideDelay.Stop();
        var head=Find<Grid>("Head");
        if(next==0||old==0){
            Pop(B("Rest"),next==0,0,version);Pop(head,next!=0,0,version);
        }
        Find<Grid>("Bridge").Visibility=next>0&&!expanded?Visibility.Visible:Visibility.Collapsed;
        if(next==2)Find<Grid>("Satellites").Visibility=Visibility.Visible;
        if(next==2||old==2){Pop(B("SideSettings"),next==2,-1,version);Pop(B("Mic"),next==2,1,version);}
        if(next==1 && !testing){
            face.Cheer();
            if(B("Toggle").IsMouseOver)wingsDelay.Start();
        }
        if(next==0 && !testing)waitForLeave=B("Rest").IsMouseOver;
    }
}