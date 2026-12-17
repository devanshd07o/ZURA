using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Speech.Synthesis;

sealed partial class Bar {
    Companion face;
    SpeechSynthesizer speaker;
    ComboBox voices;
    void Preferences(bool on){SwitchPage(on?1:0);}
    void RequireKey(){Fold(true);Preferences(true);key.Focus();Status("Add a session key, then choose Done.");}
    void InitAppearance(){
        InitMotion();
        face=new Companion(Find<Viewport3D>("Mascot"),B("Toggle"),Find<FrameworkElement>("Ground"));
        Tip("Demo","Preview four gestures","Play the thinking animations locally. No key or connection needed.");
        B("Demo").Click+=delegate{Silence();face.Demo();Status(SystemParameters.ClientAreaAnimation?"Motion preview  ·  No data shared":"Windows animations are off.");};
        key.PasswordChanged+=delegate{voiceConsent=false;Find<TextBlock>("KeyHint").Visibility=key.SecurePassword.Length==0?Visibility.Visible:Visibility.Collapsed;};
        voices=Find<ComboBox>("Voices");voices.Items.Add("System default");voices.SelectedIndex=0;
        voices.DropDownOpened+=delegate{
            if(voices.Items.Count!=1)return;
            try{using(var detector=new SpeechSynthesizer()){
                foreach(var voice in detector.GetInstalledVoices())if(voice.Enabled)voices.Items.Add(voice.VoiceInfo.Name);
            }}catch{Status("No extra Windows voice available.");}
        };
        B("Speak").Click+=delegate{
            if(speaker!=null){Silence();return;}
            if(String.IsNullOrWhiteSpace(reply.Text)||capture!=null||job!=null)return;
            try{
                var s=new SpeechSynthesizer();speaker=s;
                if(voices.SelectedIndex>0)s.SelectVoice((string)voices.SelectedItem);
                s.SetOutputToDefaultAudioDevice();face.Speaking=true;Badge("Speaking");
                B("Speak").Content="Stop speaking";
                s.SpeakCompleted+=delegate{if(!closing)w.Dispatcher.BeginInvoke(new Action(delegate{if(speaker==s)Silence();}));};
                s.SpeakAsync(reply.Text);
            }catch{Silence();Status("Windows voice unavailable. No audio sent.");}
        };
    }
    void Silence(){
        if(speaker==null)return;
        var s=speaker;speaker=null;face.Speaking=false;
        try{s.SpeakAsyncCancelAll();s.Dispose();}catch{}
        B("Speak").Content="Read aloud";Badge("Ready");
    }
    static void CheckSpeech(){
        using(var speech=new SpeechSynthesizer())
        using(var ms=new System.IO.MemoryStream()){
            speech.SetOutputToWaveStream(ms);speech.Speak("Ready");speech.SetOutputToNull();
            if(ms.Length<300)throw new Exception("Silent output");
        }
    }
}
