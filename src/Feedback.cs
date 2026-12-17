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

    const int SceneFrames=420;
    int benchFrames;
    readonly double[] intervals=new double[SceneFrames-1];
    double benchStart,previousSwap,hudCost,otherCost;
    int updates;
    bool Benchmark(Size size,Point mouse)
    {
        int scene=(benchFrames-1)/SceneFrames,index=(benchFrames-1)%SceneFrames;
        if(index==0)
        {
            Reset();
            if(scene==2)camera=player=new P(0,-Town.Edge+6);
            if(scene==3)
            {
                for(int i=0;i<40&&enemies.Count<EnemyLimit;i++){clock=nextWave;TickReinforcements();}
                foreach(var enemy in enemies)enemy.AlertUntil=clock+20;
                invuln=20;
            }
            updates=0;hudCost=otherCost=0;
        }
        double begin=watch.Elapsed.TotalSeconds;
        float dt=1f/FrameLimit;
        wind+=dt;
        if(scene==1&&index%29==0)PrepareCombatPreview();
        Step(dt,scene==0?new P(0,-.36f):new P(),false,false,scene==0,false);
        bool refresh=index%(FrameLimit/20)==0;
        Draw(size,mouse,refresh);SwapBuffers(Dc);
        double now=watch.Elapsed.TotalSeconds;
        if(index==0)benchStart=now;
        else
        {
            intervals[index-1]=(now-previousSwap)*1000;
            if(refresh){updates++;hudCost+=now-begin;}else otherCost+=now-begin;
        }
        previousSwap=now;
        if(index==SceneFrames-1)
        {
            Array.Sort(intervals);
            File.AppendAllText(preview+".log",Environment.NewLine+(scene==0?"Town":scene==1?"Combat":scene==2?"Forest":"Swarm")+" FPS "+
                (index/(now-benchStart)).ToString("F1")+" cap "+FrameLimit+" monsters "+enemies.Count+
                " p99 ms "+intervals[(int)(index*.99)].ToString("F2")+" >16.67ms "+Array.FindAll(intervals,x=>x>16.67).Length+
                " work ms (HUD/regular) "+(1000*hudCost/updates).ToString("F2")+"/"+(1000*otherCost/(index-updates)).ToString("F2"));
        }
        return ++benchFrames>4*SceneFrames;
    }
}
