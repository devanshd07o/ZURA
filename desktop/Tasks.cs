using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

sealed partial class Bar {
    int Choose(string heading,string hint,List<string> choices,int index){
        var d=new Window{Owner=w,WindowStartupLocation=WindowStartupLocation.CenterScreen,Title=heading,
            Width=Math.Min(435,SystemParameters.WorkArea.Width-15),SizeToContent=SizeToContent.Height,
            WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,Topmost=true,ShowInTaskbar=false,
            AllowsTransparency=true,Background=Brushes.Transparent,FontSize=15,FontFamily=w.FontFamily,Foreground=Brushes.White};
        d.Resources=w.Resources;if(testing)d.Opacity=0;
        var panel=new StackPanel{Margin=new Thickness(20)};
        d.Content=new Border{Background=(Brush)w.FindResource("Surface"),BorderBrush=(Brush)w.FindResource("Rim"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(23),Child=panel};
        panel.Children.Add(new TextBlock{Text=heading,FontSize=19,FontWeight=FontWeights.SemiBold});
        panel.Children.Add(new TextBlock{Text=hint,TextWrapping=TextWrapping.Wrap,Foreground=Ink("#D1CBC3"),Margin=new Thickness(0,12,0,14)});
        var options=new ComboBox{ItemsSource=choices,SelectedIndex=index,Margin=new Thickness(0,0,0,13)};
        panel.Children.Add(options);
        var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
        panel.Children.Add(buttons);
        var cancel=new Button{Content="Cancel",IsDefault=true,IsCancel=true};
        var ok=new Button{Content="Continue",Background=(Brush)w.FindResource("Pearl"),Foreground=Ink("#2C211A"),Margin=new Thickness(9,0,0,0),IsEnabled=index>=0};
        options.SelectionChanged+=delegate{ok.IsEnabled=options.SelectedIndex>=0;};
        buttons.Children.Add(cancel);buttons.Children.Add(ok);
        ok.Click+=delegate{d.DialogResult=true;};d.Loaded+=delegate{cancel.Focus();};
        return d.ShowDialog()==true?options.SelectedIndex:-1;
    }
    void Route(Site site){
        var items=new List<string>{"Windows default browser"};
        foreach(string b in Site.Names)if(Site.Exe(b)!=null)items.Add(b);
        int selected=site.Browser==null?0:items.IndexOf(site.Browser);
        items.Add("Find in installed Windows apps");
        int idx=Choose("Open "+site.Name,site.Url+"\n"+(selected<0?site.Browser+" not detected. Pick another option. ": "")+"The browser chooses its current profile. Switch profiles or accounts in the browser if needed. Windows apps searches installed names locally.",items,site.NeedsChoice?-1:selected);
        if(idx<0){Status("Cancelled.");return;}
        if(idx<items.Count-1){Execute(site.BrowserStep(idx==0?null:items[idx]));return;}
        try{
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
            dynamic folder=shell.NameSpace("shell:AppsFolder");
            var matches=new List<object>();var labels=new List<string>();
            foreach(dynamic item in folder.Items()){
                string name=item.Name;
                if(!String.Equals(name,site.Name,StringComparison.OrdinalIgnoreCase))continue;
                string id=item.Path;if(String.IsNullOrEmpty(id))continue;
                labels.Add(name+"  ·  "+id);matches.Add(item);
            }
            if(matches.Count==0){Status("No installed "+site.Name+" app found. Choose a browser or try Win + S.");return;}
            int i=matches.Count==1?0:Choose("Choose an app","Check its ID before opening.",labels,-1);
            if(i<0)return;
            dynamic choice=matches[i];
            Execute(new Step("Launch installed Windows app",labels[i],delegate{
                if(labels[i]!=(string)choice.Name+"  ·  "+(string)choice.Path)throw new InvalidOperationException();
                choice.InvokeVerb();return "Windows app launch requested.";
            }));
        }catch{Status("Windows app search unavailable. Use Win + S or choose a browser.");}
    }
    void DispatchTask(string text){
        try{
            var batch=OpenBatch.Parse(text);
            if(batch!=null)text=OpenBatch.Normalize(text);
            if(batch!=null&&batch.Items.Count>1){
                if(!Review("Open "+batch.Items.Count+" targets?",batch.Preview(),false,true))return;
                Status(batch.Run(s=>s.Execute((a,b)=>true)));return;
            }
            var site=Site.Match(text);
            if(site!=null){Route(site);return;}
            if(WindowCommand(OpenBatch.Normalize(text))){WindowTask(OpenBatch.Normalize(text));return;}
            Execute(batch!=null?batch.Items[0]:Step.Parse(text));
        }catch{Status("Unable to review this task. No retry.");}
    }
}
