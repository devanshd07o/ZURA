using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Threading;

// All meshes are generated here. Only transforms change during animation.
sealed class Companion {
    readonly Model3DGroup head=new Model3DGroup();
    readonly AxisAngleRotation3D yaw=new AxisAngleRotation3D(new Vector3D(0,1,0),0);
    readonly AxisAngleRotation3D tilt=new AxisAngleRotation3D(new Vector3D(0,0,1),0);
    readonly TranslateTransform3D floatY=new TranslateTransform3D();
    readonly AxisAngleRotation3D pitch=new AxisAngleRotation3D(new Vector3D(1,0,0),0);
    readonly FrameworkElement shadow;
    readonly ScaleTransform shadowSize=new ScaleTransform();
    double started,previewUntil,landed=-1,lastRoll,lastPitch,lastYaw,lastHeight,lastX,lastY;
    bool thinking;
    public bool Thinking{
        get{return thinking;}
        set{
            if(value==thinking)return;
            thinking=value;
            if(value){previewUntil=0;started=clock.Elapsed.TotalSeconds;}
            else Land();
        }
    }
    public void Demo(){
        if(thinking||Listening||Speaking)return;
        started=clock.Elapsed.TotalSeconds;
        previewUntil=started+8.8;
    }
    public void StopDemo(){if(previewUntil>0){previewUntil=0;Land();}}
    static double Wrap(double v){return v-360*Math.Round(v/360);}
    void Land(){
        landed=clock.Elapsed.TotalSeconds;
        lastYaw=Wrap(yaw.Angle);lastPitch=Wrap(pitch.Angle);lastRoll=Wrap(tilt.Angle);
        lastHeight=floatY.OffsetY;lastX=body.ScaleX;lastY=body.ScaleY;
        scale=1;speed=look=0;
    }
    static double Unit(double p){return Math.Max(0,Math.Min(1,p));}
    static double Smooth(double p){p=Unit(p);return p*p*(3-2*p);}
    static double Arc(double p){p=Unit(p);return 4*p*(1-p);}
    void SetSquash(double sx,double sy,double height){
        body.ScaleX=sx;body.ScaleY=sy;body.ScaleZ=Math.Sqrt(sx*sy);floatY.OffsetY=height;
        shadowSize.ScaleX=shadowSize.ScaleY=1-Unit(height/.50)*.48;
        shadow.Opacity=1-Unit(height/.50)*.64;
    }
    // A ballistic arc is bracketed by a wind-up and a damped landing.
    public void Gesture(double seconds){
        int phase=((int)(seconds/2.2))%4;
        double t=seconds%2.2;
        double u=(t-.17)/1.04;
        double bend=Arc(t/.17)*.84+Arc((t-1.21)/.17)*.94;
        double air=Arc(u),spin=Smooth(u),lean=Math.Sin(Math.PI*2*spin);
        double high=.385*air,turn=0,roll=0,nod=0,shrinking=.20*air;
        double blink=1-.90*Arc((t-1.19)/.165);
        switch(phase){
            case 0:turn=360*spin;roll=8*lean;nod=7*lean;break;
            case 1:
                double a=Arc((t-.17)/.52),b=Arc((t-.69)/.52);
                high=.21*a+.34*b;shrinking=.10*a+.20*b;
                bend+=.48*Arc((t-.62)/.14);turn=21*(a-b);roll=-12*(a-b);break;
            case 2:roll=-360*spin;turn=9*lean;shrinking=.31*air;high=.315*air;break;
            default:turn=34*lean;roll=14*lean;nod=12*air;
                shrinking=.09*air;high=.12*air;blink*=1-.90*Arc((t-.52)/.14);break;
        }
        double spring=t<1.38?0:.048*Math.Sin(26*(t-1.38))*Math.Exp(-7*(t-1.38));
        Pose(blink,.6+.4*air,turn,phase==1?.45*air:0);
        tilt.Angle=roll;pitch.Angle=nod;
        SetSquash(1-shrinking+.10*bend-spring,1-shrinking-.15*bend+spring,high-.095*bend+.50*spring);
    }
    readonly ScaleTransform3D eyes=new ScaleTransform3D(1,1,1,0,.025,0);
    readonly ScaleTransform3D mouth=new ScaleTransform3D(1,1,1,0,-.221,0);
    readonly ScaleTransform3D grin=new ScaleTransform3D(1,1,1,0,-.13,0);
    readonly ScaleTransform3D body=new ScaleTransform3D();
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly DispatcherTimer animation=new DispatcherTimer(DispatcherPriority.Background);
    readonly Random rand=new Random();
    readonly Button trigger;
    double nextBlink=2.2,look,smile,scale=1,speed,cheerUntil,settle;
    public bool Listening,Speaking;
    public void Cheer(){cheerUntil=clock.Elapsed.TotalSeconds+2.5;}
    static Color Tint(string c){return (Color)ColorConverter.ConvertFromString(c);}
    static Material Paint(string tint,int shine){
        var group=new MaterialGroup();
        group.Children.Add(new DiffuseMaterial(new SolidColorBrush(Tint(tint))));
        group.Children.Add(new SpecularMaterial(new SolidColorBrush(Color.FromArgb((byte)shine,245,253,255)),46));
        group.Freeze();return group;
    }
    // Unit sphere, with explicitly outward-facing triangles and smooth normals.
    static MeshGeometry3D Sphere(int n){
        var m=new MeshGeometry3D();
        for(int j=0;j<=n;j++){
            double v=Math.PI*((double)j/n-.5);
            for(int i=0;i<=2*n;i++){
                double u=Math.PI*i/n,x=Math.Cos(v)*Math.Sin(u),y=Math.Sin(v),z=Math.Cos(v)*Math.Cos(u);
                m.Positions.Add(new Point3D(x,y,z));m.Normals.Add(new Vector3D(x,y,z));
                if(i>0 && j>0){
                    int a=m.Positions.Count-1,b=a-(2*n+1);
                    foreach(int idx in new[]{b-1,b,a,a,a-1,b-1})m.TriangleIndices.Add(idx);
                }
            }
        }
        m.Freeze();return m;
    }

    static readonly MeshGeometry3D large=Sphere(28),small=Sphere(12);
    void Ball(double x,double y,double z,double w,double h,double d,Material paint,Transform3D anim=null,double angle=0){
        var tr=new Transform3DGroup();tr.Children.Add(new ScaleTransform3D(w,h,d));
        if(angle!=0)tr.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0,0,1),angle)));
        tr.Children.Add(new TranslateTransform3D(x,y,z));if(anim!=null)tr.Children.Add(anim);
        var mesh=new GeometryModel3D(w>.3?large:small,paint){Transform=tr};
        head.Children.Add(mesh);
    }
    public Companion(Viewport3D view,Button button,FrameworkElement ground){
        shadow=ground;shadow.RenderTransformOrigin=new Point(.5,.5);shadow.RenderTransform=shadowSize;
        trigger=button;
        view.Camera=new OrthographicCamera(new Point3D(0,.065,5),new Vector3D(0,0,-1),new Vector3D(0,1,0),2.54);
        var group=new Model3DGroup();
        group.Children.Add(new AmbientLight(Tint("#727070")));
        group.Children.Add(new DirectionalLight(Tint("#FFF9EB"),new Vector3D(.52,-.84,-.68)));
        group.Children.Add(new DirectionalLight(Tint("#E6CBB7"),new Vector3D(-.92,.18,-.15)));
        group.Children.Add(new DirectionalLight(Tint("#FFE7D0"),new Vector3D(.33,-.7,.7)));
        var shell=Paint("#F5D6B2",112);var inner=Paint("#B25225",145);var dark=Paint("#241D1B",44);
        var blush=Paint("#FF856D",28);var white=new EmissiveMaterial(Brushes.White);
        var mint=Paint("#FB823D",155);
        // Pair of swept fins, headphone shells, and softly recessed pads.
        foreach(int s in new[]{-1,1}){
            Ball(.54*s,.599,-.09,.232,.392,.205,shell,null,-31*s);
            Ball(.555*s,.63,.045,.142,.278,.146,inner,null,-31*s);
            Ball(.839*s,-.046,-.044,.227,.335,.32,inner,null,9*s);
            Ball(.96*s,-.047,.015,.142,.26,.249,mint,null,9*s);
        }
        Ball(0,0,0,.93,.76,.73,shell);
        Ball(0,-.09,.21,.851,.613,.567,Paint("#FFEDD5",20));
        foreach(int s in new[]{-1,1}){
            Ball(.338*s,.025,.74,.104,.171,.072,dark,eyes);
            Ball(.338*s-.028,.087,.807,.032,.041,.014,white,eyes);
            Ball(.338*s+.032,-.042,.802,.016,.018,.011,white,eyes);
            Ball(.525*s,-.144,.66,.114,.055,.026,blush,null,7*s);
            Ball(.513*s,-.129,.686,.028,.01,.01,white);
        }
        for(int i=-7;i<=7;i++){
            double f=i/7.0;
            Ball(.145*f,-.218+.086*f*f,.785-.008*f*f,.025,.025,.027,dark,grin);
        }
        Ball(0,-.214,.785,.08,.049,.024,dark,mouth);
        Ball(0,-.24,.808,.046,.019,.01,blush,mouth);
        var motion=new Transform3DGroup();
        motion.Children.Add(body);motion.Children.Add(new RotateTransform3D(yaw));
        motion.Children.Add(new RotateTransform3D(pitch));motion.Children.Add(new RotateTransform3D(tilt));motion.Children.Add(floatY);
        head.Transform=motion;group.Children.Add(head);view.Children.Add(new ModelVisual3D{Content=group});
        button.Click+=delegate{Cheer();speed=-.044;};
        button.MouseEnter+=delegate{Cheer();};
        animation.Interval=TimeSpan.FromMilliseconds(40);
        animation.Tick+=delegate{Update();};
        view.IsVisibleChanged+=delegate{if(view.IsVisible&&SystemParameters.ClientAreaAnimation){nextBlink=clock.Elapsed.TotalSeconds+1.2;animation.Start();}else animation.Stop();};
        view.Unloaded+=delegate{animation.Stop();};
        Pose(1,1,0,0);
    }
    public void Pose(double blink,double happy,double turn,double talk){
        eyes.ScaleY=blink;eyes.ScaleX=1+(1-blink)*.18;
        grin.ScaleX=.82+.25*happy;grin.ScaleY=.6+.52*happy;
        mouth.ScaleY=.04+talk*1.8;
        mouth.ScaleX=.1+talk;
        yaw.Angle=turn;tilt.Angle=-turn*.23;
    }
    void Update(){
        if(!SystemParameters.ClientAreaAnimation){Pose(1,1,0,0);pitch.Angle=0;SetSquash(1,1,0);animation.Stop();return;}
        double t=clock.Elapsed.TotalSeconds;
        if(previewUntil>0 && (t>previewUntil||Speaking||Listening))StopDemo();
        if(thinking||previewUntil>0||t-landed<.235){
            if(animation.Interval.TotalMilliseconds!=25)animation.Interval=TimeSpan.FromMilliseconds(25);
            if(thinking||previewUntil>0)Gesture(t-started);
            else{
                double p=Unit((t-landed)/.215),q=1-Smooth(p);
                Pose(1,1,q*lastYaw,0);tilt.Angle=q*lastRoll;pitch.Angle=q*lastPitch;
                SetSquash(1+(lastX-1)*q,1+(lastY-1)*q,lastHeight*q);
            }
            return;
        }
        pitch.Angle=0;body.ScaleZ=1;shadow.Opacity=1;shadowSize.ScaleX=shadowSize.ScaleY=1;
        bool active=trigger.IsMouseOver||Speaking||Listening||t<cheerUntil;
        if(active)settle=t+.65;
        bool moving=active||t<settle;
        int ms=moving||t>nextBlink-.15?40:125;
        if(animation.Interval.TotalMilliseconds!=ms)animation.Interval=TimeSpan.FromMilliseconds(ms);
        double blink=1;
        if(t>nextBlink){
            double p=(t-nextBlink)/.21;
            blink=Math.Max(.105,Math.Abs(2*p-1));
            if(p>=1){blink=1;nextBlink=t+2.3+rand.NextDouble()*2.8;}
        }
        if(!moving){
            if(ms==40 || eyes.ScaleY!=1 || floatY.OffsetY!=0){
                scale=1;speed=look=floatY.OffsetY=0;
                body.ScaleX=body.ScaleY=1;Pose(blink,1,0,0);
            }
            return;
        }
        bool hot=trigger.IsMouseOver||Listening||t<cheerUntil;
        smile+=((hot?1:.38)-smile)*.19;
        double target=Thinking?11*Math.Sin(4*t):Math.Sin(1.58*t)*4.3;
        if(trigger.IsMouseOver)target=18*(System.Windows.Input.Mouse.GetPosition(trigger).X/Math.Max(1,trigger.ActualWidth)-.5);
        look+=(target-look)*.17;
        speed=(speed+((hot?1.045:1)-scale)*.25)*.74;scale+=speed;
        body.ScaleX=body.ScaleY=scale;
        floatY.OffsetY=.043*Math.Sin(t*2.4)*Math.Min(1,(settle-t)/.65)+(Listening?.021*Math.Sin(t*10):0);
        Pose(blink,smile,look,Speaking?.50+.43*Math.Sin(17*t):Listening?.38:0);
    }
}