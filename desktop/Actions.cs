using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;

sealed class Step {
    public readonly string Title, Details;
    readonly Func<string> run;
    internal Step(string title,string details,Func<string> apply){Title=title;Details=details;run=apply;}
    public string Execute(Func<string,string,bool> approve){
        if(!approve(Title,Details))return "Cancelled. No action taken.";
        return run();
    }
    static string SystemApp(string exe,string args){
        string path=Path.Combine(Environment.SystemDirectory,exe);
        if(!File.Exists(path))throw new FileNotFoundException();
        Process.Start(new ProcessStartInfo(path,args){UseShellExecute=false});
        return "Launch requested. No further action queued.";
    }
    static string Folder(Environment.SpecialFolder name){
        return Environment.GetFolderPath(name);
    }
    public static string WriteNote(string path,string body){
        using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        using(var w=new StreamWriter(f,new UTF8Encoding(true)))w.Write(body);
        return path;
    }
    public static Step Note(string body){
        string docs=Folder(Environment.SpecialFolder.MyDocuments);
        if(String.IsNullOrWhiteSpace(body)||!Directory.Exists(docs))return null;
        string file=Path.Combine(docs,"AeroCue-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,6)+".txt");
        return new Step("Create one text file",file+"\nYour Documents folder may sync to the cloud.\n\n"+body,
           delegate{return "Saved "+WriteNote(file,body);});
    }
    public static Step Parse(string input){
        string text=input.Trim();
        if(text.Length==0||text.Length>4000)return null;
        const RegexOptions options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
        var cmd=Regex.Match(text,@"^(?:(?:open|launch|start)\s+)?(notepad|calculator|calc|paint|downloads|documents|नोटपैड|कैलकुलेटर|पेंट|डाउनलोड्स|डॉक्यूमेंट्स)(?:\s+(?:kholo|khol do|open karo|खोलो|खोल दो|ओपन करो))?[.!।]?$",options);
        if(cmd.Success){
            string name=cmd.Groups[1].Value.ToLowerInvariant();
            string exe;
            switch(name){
                case "notepad":case "नोटपैड":exe="notepad.exe";break;
                case "calc":case "calculator":case "कैलकुलेटर":exe="calc.exe";break;
                case "paint":case "पेंट":exe="mspaint.exe";break;
                default:
                    string folder=name=="downloads"||name=="डाउनलोड्स"?
                      Path.Combine(Folder(Environment.SpecialFolder.UserProfile),"Downloads"):Folder(Environment.SpecialFolder.MyDocuments);
                    if(!Directory.Exists(folder))return null;
                    return new Step("Open this folder",folder,delegate{
                        Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),"\""+folder+"\""){UseShellExecute=false});
                        return "Folder open requested.";
                    });
            }
            return new Step("Launch one application",Path.Combine(Environment.SystemDirectory,exe),delegate{return SystemApp(exe,"");});
        }
        var task=Regex.Match(text,@"^(new note|note banao|नोट बनाओ|नया नोट|search|search karo|सर्च करो|खोजो|copy|कॉपी करो|calculate|हिसाब करो)(?:\s*[:：]\s*|\s+)(.+)$",options|RegexOptions.Singleline);
        if(!task.Success)return null;
        string arg=task.Groups[2].Value.Trim();
        if(arg.Length==0)return null;
        switch(task.Groups[1].Value.ToLowerInvariant()){
            case "copy":case "कॉपी करो":
                return new Step("Replace clipboard text","Clipboard history or cloud sync may keep a copy.\n\n"+arg,delegate{Clipboard.SetText(arg);return "Copied to clipboard.";});
            case "search":case "search karo":case "सर्च करो":case "खोजो":
                if(arg.Length>500||Regex.IsMatch(arg,@"[\p{Cc}\p{Cf}]"))return null;
                string url="https://www.google.com/search?q="+Uri.EscapeDataString(arg);
                return new Step("Search Google in your browser","Send this query to Google\n\n"+arg+"\n\n"+url,delegate{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});return "Search requested in your browser.";});
            case "calculate":case "हिसाब करो":
                var pair=Regex.Match(arg,@"^(-?[0-9]{1,12}(?:\.[0-9]{1,8})?)\s*([+*/×÷-])\s*(-?[0-9]{1,12}(?:\.[0-9]{1,8})?)$");
                if(!pair.Success)return null;
                return new Step("Calculate locally",arg,delegate{
                    decimal a=decimal.Parse(pair.Groups[1].Value,CultureInfo.InvariantCulture);
                    decimal b=decimal.Parse(pair.Groups[3].Value,CultureInfo.InvariantCulture);
                    switch(pair.Groups[2].Value){
                        case "+":return (a+b).ToString();
                        case "-":return (a-b).ToString();
                        case "*":case "×":return (a*b).ToString();
                        default:return b==0?"Cannot divide by zero.":(a/b).ToString();
                    }
                });
            default:return Note(arg);
        }
    }
}
