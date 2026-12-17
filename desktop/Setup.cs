using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Diagnostics;
using System.Windows.Forms;

static class Setup{
    static bool Confirm(string text){
        return MessageBox.Show(text,"AeroCue Preview",MessageBoxButtons.YesNo,MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2)==DialogResult.Yes;
    }
    static void Unpack(string dir){
        if(Directory.Exists(dir)||File.Exists(dir))throw new IOException("Destination already exists. No files replaced.");
        var asm=Assembly.GetExecutingAssembly();
        using(Stream payload=asm.GetManifestResourceStream("payload.zip"))
        using(var hash=SHA256.Create())
        using(var reader=new StreamReader(asm.GetManifestResourceStream("sha256"))){
            if(BitConverter.ToString(hash.ComputeHash(payload)).Replace("-","")!=reader.ReadToEnd().Trim().ToUpperInvariant())
                throw new InvalidDataException("Package integrity check failed.");
            payload.Position=0;
            string stage=dir+"-installing-"+Guid.NewGuid().ToString("N");
            Directory.CreateDirectory(stage);
            using(var zip=new ZipArchive(payload,ZipArchiveMode.Read)){
                foreach(var item in zip.Entries){
                    string file=Path.GetFullPath(Path.Combine(stage,item.FullName));
                    if(!file.StartsWith(stage+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)||item.FullName.Contains(":"))
                        throw new InvalidDataException("Unexpected archive entry.");
                    if(item.Name.Length==0){Directory.CreateDirectory(file);continue;}
                    Directory.CreateDirectory(Path.GetDirectoryName(file));
                    using(var dest=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    using(var source=item.Open())source.CopyTo(dest);
                }
            }
            Directory.Move(stage,dir);
        }
    }
    [STAThread]static int Main(string[] args){
        try{
            if(args.Length==2&&args[0]=="--verify-package"){
                string check=Path.Combine(Path.GetFullPath(args[1]),"package-test-"+Guid.NewGuid().ToString("N").Substring(0,8));
                Unpack(check);
                Console.WriteLine(check);
                return 0;
            }
            if(args.Length!=0)return 2;
            var folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","AeroCue");
            string app=Path.Combine(folder,"AeroCue.exe");
            if(Directory.Exists(folder)){
                MessageBox.Show("This location already exists. No files changed.\n"+folder);
                return 1;
            }
            if(!Confirm("Install AeroCue Preview for this user?\n\n"+folder+"\n\nNo startup entry, model downloads or account changes. A desktop shortcut is optional. To uninstall, close the app and delete its folder and shortcut."))return 0;
            Unpack(folder);
            string linkPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"AeroCue.lnk");
            if(!File.Exists(linkPath) && Confirm("Create a shortcut on your desktop?")){
                dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                dynamic link=shell.CreateShortcut(linkPath);
                link.TargetPath=app;link.WorkingDirectory=folder;link.Save();
            }
            if(Confirm("Installed in\n"+folder+"\n\nOpen the top-center bar now?"))
                Process.Start(new ProcessStartInfo(app){WorkingDirectory=folder,UseShellExecute=false});
            return 0;
        }catch(Exception e){
            if(args.Length==0)MessageBox.Show("Setup stopped. "+e.Message,"AeroCue Preview");
            else Console.Error.WriteLine(e);
            return 1;
        }
    }
}
