using System;
using System.IO;
using System.Media;

internal sealed class Sounds : IDisposable
{
    internal const int Collect=0,Hurt=1,Dash=2,HitAlt=3,Return=4,Fireball=5,Storm=6,Freeze=7,Impact=8,Thunder=9,Hit=10,FireHit=11,StormHit=12,Coin=13,Gather=14,Rise=15,Vanishing=16;
    const int Rate=24000;
    const double Tau=2*Math.PI;
    readonly SoundPlayer[] players=new SoundPlayer[Vanishing+1];
    readonly MemoryStream[] streams=new MemoryStream[Vanishing+1];
    int active=-1;
    bool alternateHit;

    internal Sounds()
    {
        Chime(Collect,.075,660,880,1109);
        Chime(Hurt,.072,221,171);
        Chime(Dash,.045,281,443);
        Chime(Return,.112,392,523,659,784,1047);
        Register(Fireball,.36,(t,n)=>Env(t,.006,.25)*(.29*Tone(t,277,244)+.26*n+.26*Tone(t,105,-65)));
        Register(Storm,.30,(t,n)=>Env(t,.009,.20)*(.18*Tone(t,670,-970)+.13*Tone(t,940,620)+.19*n*Math.Sin(Tau*31*t)));
        Register(Freeze,.48,(t,n)=>Env(t,.010,.33)*(.19*Tone(t,1130,90)+.14*Tone(t,1740,-180)+.13*Tone(t,2390,300))+.22*n*Env(t,.005,.072));
        Register(Impact,.34,Explosion);
        Register(Thunder,.29,Thunderclap);
        Register(Hit,.18,HitCue);
        Register(HitAlt,.18,(t,n)=>HitCue(t*1.075,n));
        Register(FireHit,.34,(t,n)=>.72*Explosion(t,n)+.83*HitCue(t*.88,n));
        Register(StormHit,.29,(t,n)=>.68*Thunderclap(t,n)+.78*HitCue(t*1.12,n));
        Chime(Coin,.077,1318,1976);
        Register(Gather,2.1,(t,n)=>Math.Sin(t*Math.PI/2.1)*(.11*Tone(t,196,93)+.08*Tone(t,294,139.5)+.05*Tone(t,784,372)));
        Register(Rise,4.7,(t,n)=>Env(t,.02,1.6)*(.20*Tone(t,131,-6)+.14*Tone(t,392,0)+.12*Tone(t,523,0)+.05*n)
            +Env(t,1.3,2.4)*(.15*Tone(t,784,0)+.11*Tone(t,987.77,0)+.07*Tone(t,1174.66,0)));
        Register(Vanishing,2.2,(t,n)=>Env(t,.012,.61)*(.17*Tone(t,1046.5,0)+.12*Tone(t,1568,0)+.08*Tone(t,2093,0)));
    }

    static double HitCue(double t,double noise)
    {
        // Short contact, falling low thump, then a soft glass overtone.
        double contact=Env(t,.001,.009)*(.19*noise+.15*Tone(t,830,-3000));
        double phase=Tau*(115*t+2.65*(1-Math.Exp(-78*t)));
        double thump=.46*Env(t,.002,.041)*Math.Sin(phase);
        double ping=Env(t,.005,.048)*(.16*Tone(t,710,-145)+.067*Tone(t,1065,-210));
        return contact+thump+ping;
    }
    static double Explosion(double t,double noise)
    {
        return Env(t,.003,.135)*(.56*Tone(t,85,-142)+.34*noise)+.10*Env(t,.019,.14)*Tone(t,151,-210);
    }
    static double Thunderclap(double t,double noise)
    {
        return Env(t,.003,.075)*(.47*noise+.15*Tone(t,734,-1400))+.39*Env(t,.007,.16)*Tone(t,67,-63);
    }

    static double Env(double t,double attack,double decay){return Math.Min(1,t/attack)*Math.Exp(-t/decay);}
    static double Tone(double t,double freq,double sweep){return Math.Sin(Tau*(freq*t+.5*sweep*t*t));}

    void Chime(int id,double length,params double[] notes)
    {
        Register(id,length*notes.Length,(t,n)=>
        {
            int index=Math.Min(notes.Length-1,(int)(t/length));
            double local=t-index*length, wave=Tone(local,notes[index],0);
            return .24*wave*Math.Min(1,local*290)*Math.Pow(Math.Max(0,1-local/length),1.6);
        });
    }

    void Register(int id,double length,Func<double,double,double> sample)
    {
        int count=(int)(Rate*length);
        using(var buffer=new MemoryStream())
        using(var writer=new BinaryWriter(buffer))
        {
            writer.Write(0x46464952);writer.Write(36+count*2);writer.Write(0x45564157);
            writer.Write(0x20746d66);writer.Write(16);writer.Write((short)1);writer.Write((short)1);
            writer.Write(Rate);writer.Write(Rate*2);writer.Write((short)2);writer.Write((short)16);
            writer.Write(0x61746164);writer.Write(count*2);
            var noise=new Random(98+id);
            for(int i=0;i<count;i++)
            {
                double t=(double)i/Rate;
                double wave=sample(t,noise.NextDouble()*2-1)*Math.Min(1,(length-t)*160);
                writer.Write((short)(Math.Max(-1,Math.Min(1,wave))*32767));
            }
            streams[id]=new MemoryStream(buffer.ToArray(),false);
        }
        players[id]=new SoundPlayer(streams[id]);players[id].Load();
    }

    internal void Play(int sound)
    {
        if(sound==Hit)
        {
            if(alternateHit)sound=HitAlt;
            alternateHit=!alternateHit;
        }
        if(active>=0)players[active].Stop();
        players[sound].Play();active=sound;
    }

    internal void StopGathering()
    {
        if(active==Gather){players[active].Stop();active=-1;}
    }

    public void Dispose()
    {
        if(active>=0)players[active].Stop();
        for(int i=0;i<players.Length;i++){players[i].Dispose();streams[i].Dispose();}
    }
}

