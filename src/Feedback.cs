using System;
using System.IO;
using System.Drawing;
using System.Collections.Generic;

internal sealed partial class Expedition
{
    sealed class Impact
    {
        internal P Center;
        internal Spell Kind;
        internal float Start,Duration,Radius;
        internal int Tint;
    }
    float shake;
    readonly List<Impact> impacts=new List<Impact>();
    void KickCamera(float power){shake=Math.Max(shake,power);}
    void AddCombatFx(P center,Spell spell,float duration,float radius,int color,float force)
    {
        impacts.Add(new Impact{Center=center,Start=clock,Duration=duration,Kind=spell,Radius=radius,Tint=color});
        KickCamera(force);
    }
    void DrawFeedback()
    {
        glEnable(Blend);glDepthMask(0);
        if(casting>Spell.Bolt)
        {
            int tint=SpellColors[(int)casting-2];
            float charge=Math.Min(1,castAge/Windup);
            float fade=1-castAge/PoseDuration;
            Ring(player.X,.129f,player.Z,.76f+.67f*charge,.074f,tint,.89f*fade);
            for(int j=0;j<9;j++)
            {
                float a=j*Tau/9+charge*2.5f;
                P at=player+new P(Cos(a),Sin(a))*(1.17f-.89f*charge)+castAim*(.64f*charge);
                Disc(at.X,.18f+.96f*charge,at.Z,.093f,.093f,tint,.88f*fade);
            }
        }
        for(int i=impacts.Count-1;i>=0;i--)
        {
            Impact hit=impacts[i];
            float t=(clock-hit.Start)/hit.Duration;
            if(t>=1){impacts.RemoveAt(i);continue;}
            float r=hit.Radius*(1-(1-t)*(1-t)*.97f);
            P center=hit.Center;
            Disc(center.X,.135f,center.Z,r,r,hit.Tint,.51f*(1-t));
            Ring(center.X,.143f,center.Z,r,Math.Min(r,.19f*(1-t)),0xfff5db,1-t);
            for(int j=0;j<14;j++)
            {
                float a=j*Tau/14+t*.26f;
                P point=center+new P(Cos(a),Sin(a))*r;
                float h=(hit.Kind==Spell.Fireball?1.9f:.88f)*Sin(t*Tau*.5f)*(.54f+.14f*(j%4));
                Color(hit.Tint,1,1-t);glBegin(Triangles);
                V(point.X-.12f,.16f,point.Z);V(point.X+.12f,.16f,point.Z);
                V(point.X+Cos(a)*.17f,.17f+h,point.Z+Sin(a)*.17f);glEnd();
            }
        }
        glDepthMask(1);glDisable(Blend);
    }

    void DrawSunlight(Size size)
    {
        glDisable(Depth);glEnable(Blend);
        Projection(1,1,-1,1);
        glBegin(Quads);
        glColor4f(1,.87f,.54f,.27f);V(-1,1,0);
        glColor4f(1,.89f,.59f,.026f);V(1,1,0);
        glColor4f(.32f,.45f,.64f,.058f);V(1,-1,0);
        glColor4f(1,.9f,.6f,.025f);V(-1,-1,0);
        glEnd();
        float slope=1.84f*size.Height/size.Width;
        for(int i=0;i<8;i++)
        {
            float x=-1.52f+i*.305f+Sin(i*12.4f+wind*.14f)*.048f-camera.X*.014f;
            float w=.06f+(i%3)*.074f;
            float opacity=i%3==0?.119f:.062f;
            glBegin(Quads);
            for(int side=-1;side<=1;side+=2)
            {
                glColor4f(1,.91f,.56f,opacity);V(x,1,0);
                glColor4f(1,.91f,.56f,0);V(x+side*w,1,0);
                V(x+slope+side*w*1.65f,-1,0);
                glColor4f(1,.91f,.56f,.003f);V(x+slope,-1,0);
            }
            glEnd();
        }
        glDisable(Blend);
    }

    int benchFrames;
    double benchStart;
    bool Benchmark(Size size,Point mouse)
    {
        if(benchFrames==1||benchFrames==81)
        {
            Reset();
            if(benchFrames==81)PrepareCombatPreview();

        }
        wind+=1f/60;
        if(benchFrames<=80)Step(1f/60,new P(0,-.36f),false,false,true,false);
        else
        {
            if(benchFrames%29==0)PrepareCombatPreview();
            Step(1f/60,new P(),false,false,false,false);
        }
        Draw(size,mouse,benchFrames%3==1);SwapBuffers(Dc);
        if(benchFrames==1||benchFrames==81)benchStart=watch.Elapsed.TotalSeconds;
        if(benchFrames==80||benchFrames==160)
        {
            File.AppendAllText(preview+".log",Environment.NewLine+(benchFrames==80?"Town":"Combat")+" FPS "+
                (79/(watch.Elapsed.TotalSeconds-benchStart)).ToString("F1")+" monsters "+enemies.Count+
                " music playing "+music.Playing+" "+music.Error);
        }
        return ++benchFrames>160;
    }
}

