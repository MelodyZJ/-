using System;
using System.Collections.Generic;

internal sealed partial class Town
{
    readonly List<P> chimneys=new List<P>();
    P fountain,pond;
    // Column-major shear keeps the roots fixed and moves taller branches farther.
    readonly float[] breezeMatrix={1,0,0,0, 0,1,0,0, 0,0,1,0, 0,0,0,1};

    static float Cycle(float t){return t-(float)Math.Floor(t);}
    static float Breeze(float time,P at)
    {
        float phase=time*1.63f-at.X*.25f-at.Z*.12f;
        return .44f+.43f*Sin(phase)+.22f*Sin(phase*1.7f+at.Z)+.14f*Sin(time*3.4f+at.X);
    }

    void DrawWindblownTree(MapPart part,float time)
    {
        float sway=Breeze(time,part.At)*part.Flex;
        breezeMatrix[4]=sway;
        breezeMatrix[6]=sway*.31f+.009f*Sin(time*2+part.At.Z);
        glPushMatrix();
        glMultMatrixf(breezeMatrix);
        glCallList(part.List);
        glPopMatrix();
    }

    static void FallingLeaves(MapPart part,float time)
    {
        float seed=part.At.X*.81f+part.At.Z*1.57f;
        float scale=part.Radius/3.9f;
        for(int i=0;i<5;i++)
        {
            float phase=seed+i*2.39f;
            float t=Cycle(time*(.215f+.038f*Sin(phase))+seed+i*.2f);
            float flutter=t*15+phase;
            float x=Cos(phase)*.86f+t*(3.03f+.39f*Sin(phase))+.29f*Sin(flutter);
            float z=Sin(phase)*.96f+.66f*t+.38f*Cos(flutter*.73f);
            float y=2.54f*(1-t)+.105f+.11f*Sin(flutter*1.5f)*(1-t);
            float fade=Math.Min(1,Math.Min(t*9,(1-t)*6));
            float size=(.115f+.026f*Sin(phase))*scale;
            glPushMatrix();
            glTranslatef(part.At.X+x*scale,y*scale,part.At.Z+z*scale);
            glRotatef(phase*63+t*410,0,1,0);
            glRotatef(62*Sin(flutter),1,0,0);
            int tint=part.Blossom?(i%2==0?0xffd7cb:0xf68385):(i%2==0?0xeca64e:0x63984e);
            glBegin(Triangles);
            Color(tint,1.07f,fade);
            V(-size,0,0);V(0,.016f,size*.58f);V(size,0,0);
            Color(tint,.85f,fade);
            V(-size,0,0);V(0,.014f,-size*.55f);V(size,0,0);
            glEnd();glPopMatrix();
        }
    }

    static void Smoke(P at,float time,float yaw,float pitch)
    {
        float seed=at.X*.37f+at.Z*.68f;
        for(int i=0;i<10;i++)
        {
            float t=Cycle(time*.245f+i*.1f+seed);
            float drift=t*t*2.85f+t*.55f+.30f*t*Breeze(time,at);
            float wave=Sin(8*t-time*1.6f+seed);
            float radius=.18f+.62f*t;
            float opacity=.72f*Math.Min(1,t*14)*(1-t);
            glPushMatrix();
            glTranslatef(at.X+drift+wave*t*.35f,4.24f+3.31f*t,at.Z+drift*.31f+.24f*t*Cos(time*2+seed+8*t));
            glRotatef(-yaw,0,1,0);glRotatef(-pitch,1,0,0);
            for(int layer=0;layer<2;layer++)
            {
                glBegin(Fan);
                int tint=layer==0?0x817f8c:0xfffaf0;
                float offset=layer==0?-.18f:.08f;
                Color(tint,1,opacity*(layer==0?.53f:1));V(0,offset*radius,0);
                Color(tint,1,0);
                for(int j=0;j<=14;j++)
                {
                    float a=Tau*j/14;
                    float r=radius*(1+.105f*Sin(a*3+seed+t*6));
                    V(r*Cos(a),r*Sin(a)*1.22f+offset*radius,0);
                }
                glEnd();
            }
            glPopMatrix();
        }
    }

    static void WaterJets(P at,float time)
    {
        glPushMatrix();glTranslatef(at.X,0,at.Z);
        for(int i=0;i<8;i++)
        {
            float angle=Tau*i/8;
            float phase=time*2.5f+angle*2;
            float reach=1.01f+.046f*Sin(phase);
            float arc=2.63f+.28f*Sin(phase);
            glPushMatrix();glRotatef(i*45,0,1,0);
            // The streams follow a parabolic arc from the upper nozzle to the lower pool.
            for(int strip=0;strip<2;strip++)
            {
                glBegin(5); // triangle strip
                for(int j=0;j<=17;j++)
                {
                    float t=j/17f;
                    float x=.12f+reach*t,y=1.44f-.98f*t+arc*t*(1-t);
                    float r=.036f-.012f*t;
                    float shine=.5f+.5f*Sin(28*t-time*15+angle);
                    Color(strip==0?0x8fe4f3:0xe8ffff,1,.58f+.38f*shine);
                    if(strip==0){V(x,y,-r);V(x,y,r);}
                    else {V(x,y-r,0);V(x,y+r,0);}
                }
                glEnd();
            }
            for(int j=0;j<5;j++)
            {
                float t=Cycle(time*1.26f+angle+j*.2f);
                float x=.12f+reach*t,y=1.44f-.98f*t+arc*t*(1-t);
                Orb(x,y,.024f*Sin(t*11+i),.034f,.039f,.033f,0xeaffff,6,4);
                float splash=Cycle(time*2.3f+j*.2f+angle);
                float a=j*2.4f+i;
                float spread=splash*.18f;
                Orb(1.11f+Cos(a)*spread,.46f+.63f*splash*(1-splash),Sin(a)*spread,.023f,.035f,.023f,0xe3fffe,6,4);
            }
            float ripple=Cycle(time*1.43f+i*.37f);
            Ring(1.09f,.457f,0,.04f+.17f*ripple,.026f,0xedffff,.83f*(1-ripple),18);
            glPopMatrix();
        }
        for(int i=0;i<14;i++)
        {
            float t=Cycle(time*1.03f+i/14f),a=i*2.4f;
            float height=1.45f+3.55f*t*(1-t);
            Orb(.30f*t*Cos(a),height,.30f*t*Sin(a),.045f,.065f,.045f,0xc1f6ff,7,4);
        }
        glPopMatrix();
    }

    static void PondRipples(P at,float time)
    {
        for(int i=0;i<5;i++)
        {
            float a=i*2.4f,t=Cycle(time*.42f+i*.38f);
            float x=at.X+Cos(a)*1.94f,z=at.Z+Sin(a)*1.28f;
            float opacity=Sin(t*Tau*.5f);
            Ring(x,.078f,z,.08f+.85f*t,.026f,0xe2fcf1,opacity*.69f);
            Ring(x,.079f,z,.05f+.61f*t,.018f,0xfff8cb,opacity*.48f);
        }
    }

    internal void DrawWeather(P camera,float width,float depth,float time,float yaw,float pitch)
    {
        glEnable(Blend);glDepthMask(0);
        if(Math.Abs(camera.X-fountain.X)<width+2&&Math.Abs(camera.Z-fountain.Z)<depth+3)
            WaterJets(fountain,time);
        if(Math.Abs(camera.X-pond.X)<width+4&&Math.Abs(camera.Z-pond.Z)<depth+4)
            PondRipples(pond,time);
        foreach(P chimney in chimneys)
            if(Math.Abs(camera.X-chimney.X)<width+4&&Math.Abs(camera.Z-chimney.Z)<depth+8)
                Smoke(chimney,time,yaw,pitch);
        foreach(var part in leafyTrees)
            if(Math.Abs(camera.X-part.At.X)<width+5&&Math.Abs(camera.Z-part.At.Z)<depth+4)
                FallingLeaves(part,time);
        glDepthMask(1);glDisable(Blend);
    }
}
