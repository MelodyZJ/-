using System;
using System.IO;
using System.Reflection;
using System.Windows.Media;

internal sealed class BackgroundMusic : IDisposable
{
    readonly MediaPlayer player=new MediaPlayer();
    string file;
    internal string Error {get;private set;}
    internal bool Playing {get{return Error==null&&player.Position.TotalMilliseconds>0;}}
    internal BackgroundMusic(int volume)
    {
        try
        {
            using(Stream source=Assembly.GetExecutingAssembly().GetManifestResourceStream("Wizard.TownOfWindmill.mp3"))
            {
                if(source==null){Error="Embedded MP3 not found";return;}
                file=Path.Combine(Path.GetTempPath(),"wizard-bgm-"+Guid.NewGuid().ToString("N")+".mp3");
                using(FileStream target=new FileStream(file,FileMode.CreateNew,FileAccess.Write))source.CopyTo(target);
            }
            player.Volume=volume/1000.0;
            player.MediaEnded+=delegate{player.Position=TimeSpan.Zero;player.Play();};
            player.MediaFailed+=(sender,args)=>Error=args.ErrorException.Message;
            player.Open(new Uri(file));
            player.Play();
        }
        catch(IOException e){Error=e.Message;}
        catch(UnauthorizedAccessException e){Error=e.Message;}
        catch(InvalidOperationException e){Error=e.Message;}
    }
    public void Dispose()
    {
        player.Close();
        if(file!=null)
        {
            try{File.Delete(file);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
}
