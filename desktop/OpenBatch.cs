using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

sealed class OpenBatch {
    public readonly List<Step> Items=new List<Step>();
    public readonly List<string> Names=new List<string>();
    public static string Normalize(string input){
        if(input==null||input.Length>600)return input;
        const RegexOptions f=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
        string value=input.Trim().TrimEnd('.',',','!','?','।').Trim();
        value=Regex.Replace(value,@"^(?:(?:hello|hey|hi|ok|okay|aero ?cue|bhai|हेलो|हैलो|भाई|अरे)[,!. ]+){1,3}","",f);
        value=Regex.Replace(value,@"^(?:(?:can|could|will|would) you |क्या आप |क्या तुम )?(?:please |प्लीज |ज़रा |जरा )?","",f);
        value=Regex.Replace(value,@"(?:,? (?:for me|please|for me please|मेरे लिए|प्लीज))$","",f);
        return value.Trim();
    }
    public static Step Browser(string part){
        const RegexOptions f=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
        string name=Regex.Replace(part,@"^(?:open|launch|start|ओपन) | (?:khol do|kholo|open karo|खोलो|खोल दो|ओपन करो)$","",f);
        name=Regex.Replace(name,@"^(?:google|microsoft|mozilla|गूगल) | browser$","",f);
        name=name.Replace("क्रोम","Chrome").Replace("ब्रेव","Brave").Replace("एज","Edge");
        string browser=Array.Find(Site.Names,x=>String.Equals(x,name,StringComparison.OrdinalIgnoreCase));
        string path=Site.Exe(browser);if(path==null)return null;
        return new Step("Open "+browser,path,delegate{
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path){UseShellExecute=false});
            return browser+" launch requested.";
        });
    }
    public static OpenBatch Parse(string input){
        if(String.IsNullOrWhiteSpace(input)||input.Length>600||Regex.IsMatch(input,@"[\p{Cf}\p{Cc}]"))return null;
        string t=Normalize(input);
        const RegexOptions flags=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
        const string prefix=@"(?:open|launch|start|ओपन)";
        const string end=@"(?:khol do|kholo|open karo|खोलो|खोल दो|ओपन करो)";
        string[] chunks=Regex.Split(t,@"\s*[,।.!;]+\s*(?:(?:and then|and|then|और|फिर|aur|phir)\s+)?|\s+(?:and then|and|then|और फिर|और|फिर|aur|phir|&)\s+|\s+(?="+prefix+@"\s)",flags);
        if(chunks.Length==0||chunks.Length>5)return null;
        bool initial=Regex.IsMatch(chunks[0],@"^(?:please )?"+prefix+@"\s",flags);
        bool final=Regex.IsMatch(chunks[chunks.Length-1],@"\s"+end+"$",flags);
        var batch=new OpenBatch();
        foreach(string chunk in chunks){
            string part=Normalize(chunk);
            if(part.Length==0)return null;
            var site=Site.Match(part);
            Step step;
            string name;
            if(site!=null){
                if(site.NeedsChoice||!(initial||final||site.ExplicitOpen))return null;
                name=site.Name;step=site.BrowserStep(site.Browser);
            }else{
                if(!(initial||final||Regex.IsMatch(part,@"^"+prefix+@"\s|\s"+end+"$",flags)))return null;
                step=Browser(part);
                if(step==null){
                    step=Step.Parse(part);
                    if(step==null||step.Title!="Launch one application")return null;
                }
                name=System.IO.Path.GetFileNameWithoutExtension(step.Details);
            }
            if(step==null)return null;
            if(batch.Names.Contains(name))continue;
            batch.Items.Add(step);batch.Names.Add(name);
        }
        return batch.Items.Count>0?batch:null;
    }
    public string Preview(){
        return String.Join("\n\n",Items.ConvertAll(x=>x.Details));
    }
    public string Run(Func<Step,string> launch){
        var result=new List<string>();
        for(int i=0;i<Items.Count;i++){
            try{launch(Items[i]);result.Add(Names[i]+" requested");}
            catch{result.Add(Names[i]+" failed");}
        }
        return String.Join("  ·  ",result);
    }
}
