using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Diagnostics;
using System.IO;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Threading.Tasks;

sealed partial class Bar {
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hwnd,out Bounds rect);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out int id);
    delegate bool EnumProc(IntPtr hwnd,IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc callback,IntPtr data);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd,System.Text.StringBuilder text,int length);
    [StructLayout(LayoutKind.Sequential)] struct Bounds{public int x,y,width,height;}
    sealed class Target{
        public string app,title;public IntPtr handle;public int id;public Bounds bounds;
        static string Caption(IntPtr h){var s=new System.Text.StringBuilder(512);GetWindowText(h,s,s.Capacity);return s.ToString();}
        public bool Valid(){
            int current;Bounds now;
            return IsWindowVisible(handle)&&!IsIconic(handle)&&GetWindowThreadProcessId(handle,out current)!=0&&current==id&&title==Caption(handle)&&GetClientRect(handle,out now)&&bounds.Equals(now);
        }
        public static List<Target> List(){
            var results=new List<Target>();
            EnumWindows(delegate(IntPtr h, IntPtr ignored){
                if(!IsWindowVisible(h)||IsIconic(h))return true;
                try{
                    int pid;GetWindowThreadProcessId(h,out pid);
                    using(var p=Process.GetProcessById(pid)){
                        string name=p.ProcessName.ToLowerInvariant();
                        if(!Regex.IsMatch(name,@"^(chrome|msedge|brave|opera|firefox|notepad|explorer)$"))return true;
                        string title=Caption(h);Bounds rect;
                        if(title.Length>0&&title!="Program Manager"&&GetClientRect(h,out rect)&&rect.width>100&&rect.height>100)
                            results.Add(new Target{handle=h,id=pid,title=title,app=name,bounds=rect});
                    }
                }catch{}
                return true;
            },IntPtr.Zero);
            return results;
        }
    }
    static string Bridge(string text,Target target,string reviewed){
        string dir=Path.Combine(home,"engine");
        var json=new JavaScriptSerializer();
        var psi=new ProcessStartInfo(Path.Combine(dir,"python.exe"),"-I -B -X utf8 bridge.py"){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,WorkingDirectory=dir
        };
        psi.EnvironmentVariables.Clear();
        psi.EnvironmentVariables["SystemRoot"]=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        psi.EnvironmentVariables["USERPROFILE"]=dir;
        psi.EnvironmentVariables["PATH"]=Environment.SystemDirectory;
        using(var p=Process.Start(psi)){
            var msg=json.Serialize(new{mode=reviewed==null?"plan":"drive",app=target.app,window=target.handle.ToInt64(),pid=target.id,width=target.bounds.width,height=target.bounds.height,text=text,approved=reviewed});
            byte[] buf=System.Text.Encoding.UTF8.GetBytes(msg+"\n");
            p.StandardInput.BaseStream.Write(buf,0,buf.Length);p.StandardInput.Close();
            if(!p.WaitForExit(6000)){p.Kill();throw new TimeoutException();}
            if(p.ExitCode!=0)throw new InvalidOperationException(p.ExitCode+" "+p.StandardError.ReadToEnd());
            return json.Deserialize<string>(p.StandardOutput.ReadToEnd());
        }
    }
    static bool WindowCommand(string text){
        return Regex.IsMatch(text,@"^(?:click |press |type |scroll |go back|go forward|page |new tab|next tab|prev(?:ious)? tab|zoom |find$|reload|open the find bar|नीचे स्क्रॉल|ऊपर स्क्रॉल|neeche scroll|upar scroll|अगला टैब|नया टैब|पीछे जाओ)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    }
    bool driving;
    async void WindowTask(string text){
        if(driving||job!=null||live!=null)return;
        if(!Review("Choose a window","List visible browser, Explorer and Notepad titles on this PC. No image or text goes online. For a named click, AeroCue will look for that exact button in your chosen window.",false,true,"List windows"))return;
        var windows=Target.List();
        if(windows.Count==0){Status("Open a browser, File Explorer or Notepad first.");return;}
        int idx=Choose("Select a window",text,windows.ConvertAll(t=>t.app+"  ·  "+t.title),-1);
        if(idx<0)return;
        var target=windows[idx];
        driving=true;
        foreach(string id in new[]{"Do","Ask","SideSettings","Mic","Toggle","Help","Snip","Clear","Minimize"})B(id).IsEnabled=false;
        question.IsEnabled=false;
        try{
            if(!target.Valid())throw new InvalidOperationException();
            string detail=target.app+"\n"+target.title+"\n\n"+text;
            if(text.StartsWith("click ",StringComparison.OrdinalIgnoreCase)){
                string label=text.Substring(6).Trim().Trim('"');
                if(!AllowedButton(label)){Status("Use a navigation button name, e.g. Click Back or Click Search.");return;}
                var button=await Task.Run(()=>ButtonIn(target,label));
                if(closing||button==null){Status("No unique visible button with that name.");return;}
                if(!Review("Click this button?",detail,false,true))return;
                if(!target.Valid())throw new InvalidOperationException();
                await Task.Run(()=>InvokeButton(target,label,button));
                Status("Button invoked. Check the selected window.");return;
            }
            string line=await Task.Run(()=>Bridge(text,target,null));
            if(closing)return;
            if(line==null){Status("Unsupported in that window. Use Type in Notepad, or Next tab in a browser.");return;}
            if(!Review("Freefall  ·  Review input",detail+"\n\n"+line+"\n\nThis brings the window forward. Typing can replace selected text. Scroll moves the pointer to its centre.",false,true))return;
            if(!target.Valid()||!SetForegroundWindow(target.handle))throw new InvalidOperationException();
            await Task.Delay(180);
            if(closing||!target.Valid()||GetForegroundWindow()!=target.handle)throw new InvalidOperationException();
            string result=await Task.Run(()=>Bridge(text,target,line));
            Status(result=="dispatched"?"Windows received input. Check the result.":"Input stopped or focus changed. Check the target.");
        }catch{Status("Cannot verify the target or input. No automatic retry.");}
        finally{
            driving=false;
            foreach(string id in new[]{"Do","Ask","SideSettings","Mic","Toggle","Help","Snip","Clear","Minimize"})B(id).IsEnabled=true;
            question.IsEnabled=true;
        }
    }
    static bool AllowedButton(string label){
        return Regex.IsMatch(label,@"\A(back|forward|search|reload|refresh|new tab|next|previous|play|pause|mute|unmute|home|पिछला|अगला|खोजें)\z",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    }
    static AutomationElement ButtonIn(Target t,string label){
        var root=AutomationElement.FromHandle(t.handle);
        var found=root.FindAll(TreeScope.Descendants,new AndCondition(
            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button),
            new PropertyCondition(AutomationElement.NameProperty,label,PropertyConditionFlags.IgnoreCase),
            new PropertyCondition(AutomationElement.IsOffscreenProperty,false),
            new PropertyCondition(AutomationElement.IsEnabledProperty,true)));
        return found.Count==1?found[0]:null;
    }
    static void InvokeButton(Target t,string label,AutomationElement expected){
        var button=ButtonIn(t,label);
        if(button==null||!Automation.Compare(expected,button)||!t.Valid()||button.Current.IsPassword)throw new InvalidOperationException();
        ((InvokePattern)button.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
    }
    static void CheckEngine(){
        var t=new Target{app="notepad",bounds=new Bounds{width=1024,height=768}};
        if(Bridge("type hello",t,null)!="type \"hello\""||Bridge("press win+r",t,null)!=null)throw new InvalidOperationException();
        t.app="chrome";
        if(Bridge("next tab",t,null)!="press control+tab"||Bridge("scroll down",t,null)!="scroll 512 384 0 360"||AllowedButton("Delete"))throw new InvalidOperationException();
    }
}
