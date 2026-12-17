using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;

internal sealed partial class Expedition
{
    const float ChargeDuration=2.1f, DissolveAt=4.6f, FlightEnd=6.9f;
    const int Aether=0x59eedf, Sun=0xffda86;
    bool departing;
    float flight,shotYaw,shotPitch;
    P launchPosition,launchCamera;
    float startFacing;
    float LiftPose {get{return departing?Ease(.38f,1.8f,flight):0;}}
    float Height {get{float t=Math.Max(0,flight-.48f);return .74f*t*t+.32f*Ease(.5f,1.6f,flight);}}
    float Dissolve {get{return Ease(DissolveAt-.22f,DissolveAt+.24f,flight);}}

    static float Ease(float a,float b,float t)
    {
        float x=Math.Max(0,Math.Min(1,(t-a)/(b-a)));
        return x*x*(3-2*x);
    }

    void BeginDeparture()
    {
        departing=true;flight=extraction=0;uploaded=false;
        launchPosition=player;launchCamera=camera;
        startFacing=(float)Math.Atan2(aim.X,aim.Z);
        dash=invuln=shake=0;moving=sprinting=rollBuffered=false;
        casting=queuedSkill=Spell.None;
        Play(Sounds.Rise);
    }

    void TickDeparture(float dt)
    {
        if(pause||won)return;
        float previous=flight;
        flight=Math.Min(FlightEnd,flight+dt);
        float u=Ease(0,.76f,flight);
        player=launchPosition*(1-u)+Town.Exit*u;
        camera=launchCamera*(1-u)+Town.Exit*u;
        float turn=Ease(.05f,1.72f,flight);
        float delta=-.12f-startFacing;
        float angle=startFacing+turn*(float)Math.Atan2(Sin(delta),Cos(delta));
        aim=new P(Sin(angle),Cos(angle));
        if(previous<DissolveAt&&flight>=DissolveAt)Play(Sounds.Vanishing);
        if(flight>=FlightEnd){won=true;uploaded=false;}
    }

    void PoseFlight()
    {
        float size=1-Dissolve;
        glTranslatef(0,Height+1.07f,0);
        glScalef(size,size,size);
        glRotatef(-14*LiftPose,1,0,0);
        glRotatef(Sin(flight*2.8f)*5*LiftPose,0,0,1);
        glTranslatef(0,-1.07f,0);
    }

    // A soft, camera-facing point with a sharp four-pointed core.
    static void Glint(float x,float y,float z,float radius,int tint,float alpha,float yaw,float pitch)
    {
        glPushMatrix();glTranslatef(x,y,z);glRotatef(-yaw,0,1,0);glRotatef(90-pitch,1,0,0);
        glScalef(radius,radius,radius);
        glBegin(Fan);Color(tint,1,alpha*.75f);V(0,0,0);Color(tint,1,0);
        for(int i=0;i<=12;i++)V(2*Cos(i*Tau/12),0,2*Sin(i*Tau/12));
        glEnd();
        Jewel(0,0,.18f,1.2f,0xfffbed,alpha);
        Jewel(0,0,.92f,.18f,0xffffff,alpha);
        glPopMatrix();
    }

    // Independent curved streamers accelerate inwards from the surrounding landscape.
    void DrawGathering(float t,float visibility)
    {
        float charge=Ease(0,ChargeDuration,t);
        float alpha=visibility*Ease(0,.35f,t);
        glPushMatrix();glTranslatef(Town.Exit.X,0,Town.Exit.Z);
        glEnable(Blend);glDepthMask(0);
        for(int i=0;i<3;i++)
        {
            float r=2.2f+(i+1)*(.52f+.75f*(1-charge));
            Ring(0,.122f,0,r,.035f,i==1?Sun:Aether,.55f*alpha,80);
        }
        for(int i=0;i<36;i++)
        {
            float a=i*Tau/36-t*.72f,r=2.95f+.6f*(1-charge);
            Disc(Cos(a)*r,.133f,Sin(a)*r,.06f,.06f,i%3==0?Sun:0xe2fffc,alpha,4);
        }
        for(int i=0;i<42;i++)
        {
            float age=t*(.60f+.065f*(i%6))+i*.618034f;
            age-=(int)age;
            float light=alpha*Ease(0,.18f,age)*(1-Ease(.89f,1,age));
            int tint=i%4==0?Sun:Aether;
            float x=0,y=0,z=0;
            glBegin(0x0008); // quad strip
            for(int j=0;j<=14;j++)
            {
                float f=j/14f,v=Math.Max(0,age-(1-f)*.29f);
                float angle=i*2.4f+v*(.95f+charge*.42f);
                float radius=(7+i%5)*(1-v*v);
                x=Cos(angle)*radius;z=Sin(angle)*radius;
                y=.22f+v*1.15f+Sin(v*Tau*.5f)*(.5f+.38f*(i%4));
                float width=(.018f+.035f*f)*f;
                Color(tint,1,light*f*f);
                V(x-width*Cos(angle),y-width,z-width*Sin(angle));
                V(x+width*Cos(angle),y+width,z+width*Sin(angle));
            }
            glEnd();
            Glint(x,y,z,.114f+.06f*charge,tint,light,departing?shotYaw:Yaw,departing?shotPitch:Pitch);
        }
        glDepthMask(1);glDisable(Blend);glPopMatrix();
    }

    [DllImport("opengl32.dll")] static extern void glFrustum(double l,double r,double b,double t,double near,double far);
    [DllImport("opengl32.dll")] static extern void glFogf(uint param,float value);
    [DllImport("opengl32.dll")] static extern void glFogfv(uint param,float[] value);
    static readonly float[] Mist={.76f,.85f,.86f,1};

    // Arc round the gate, lower to eye level, then tilt skywards and follow the rider.
    void FlightCamera(Size size)
    {
        float push=Ease(0,2.75f,flight),tilt=Ease(.75f,4.62f,flight),pull=Ease(3.76f,6.32f,flight);
        shotYaw=Yaw-56*Ease(0,2.65f,flight)+95*Ease(1.93f,5.65f,flight);
        shotPitch=Pitch-31*push-37*tilt-18*pull;
        float half=HalfView-8.52f*push+2.93f*pull;
        float distance=half/(.015f+.325f*push);
        float focus=.35f+1.19f*Ease(0,1.25f,flight)+Math.Min(Height,15.35f)+2.7f*pull;
        // Keep the near plane proportional to the dolly distance to retain depth precision.
        float near=distance*.23f;
        float v=near*half/distance,h=v*size.Width/size.Height;
        glMatrixMode(0x1701);glLoadIdentity();glFrustum(-h,h,-v,v,near,distance+170);
        glMatrixMode(0x1700);glLoadIdentity();
        glTranslatef(0,0,-distance);
        glRotatef(shotPitch,1,0,0);glRotatef(shotYaw,0,1,0);
        glTranslatef(-camera.X,-focus,-camera.Z);
        glFogf(0x0B65,0x2601);glFogfv(0x0B66,Mist);
        glFogf(0x0B63,distance+6);glFogf(0x0B64,distance+48);
    }

    static void SkyStrip(float bottom,float top,int low,int high)
    {
        glBegin(Quads);
        Color(low);V(-1,bottom,0);V(1,bottom,0);
        Color(high);V(1,top,0);V(-1,top,0);
        glEnd();
    }

    void DrawSky()
    {
        Projection(1,1,-1,1);glDisable(Depth);glDisable(Blend);
        float dusk=Ease(2.9f,5.9f,flight);
        float horizon=.3f-2.08f*dusk;
        SkyStrip(-4,horizon,0xffdeb7,0xbfd9df);
        SkyStrip(horizon,horizon+1.05f,0xbfd9df,0x407fa3);
        SkyStrip(horizon+1.05f,horizon+2.1f,0x407fa3,0x263360);
        SkyStrip(horizon+2.1f,4,0x263360,0x101631);
        glEnable(Blend);
        glPushMatrix();glRotatef(90,1,0,0);
        for(int i=0;i<220;i++)
        {
            float x=2*((i*.618034f)%1)-1;
            float z=3.95f*((i*.312347f)%1)-.74f-dusk*1.24f;
            float light=dusk*(.68f+.30f*Sin(i*32+flight*2));
            float r=i%9==0?.0048f:.0023f;
            Jewel(x,z,r,r*1.8f,0xfffdea,light);
            if(i%9==0)Jewel(x,z,r*1.6f,r*.44f,0xfffdea,light);
        }
        glPopMatrix();glDisable(Blend);
    }

    // A sheet through the axis of the beam has a bright core and a feathered halo.
    // Depth testing lets the hero silhouette remain clear in front of the light.
    void LightColumn(float strength)
    {
        float top=42*Ease(0,.54f,flight);
        float radius=.22f+1.08f*Ease(.08f,.73f,flight)+.05f*Sin(flight*8);
        glPushMatrix();glRotatef(-shotYaw,0,1,0);
        glBegin(Quads);
        for(int i=-48;i<48;i++)
        {
            for(int k=0;k<2;k++)
            {
                float f=(i+k)/16f;
                float glow=(float)Math.Exp(-f*f*1.13f);
                float core=(float)Math.Exp(-f*f*5);
                glColor4f(.19f+core*.81f,.88f+.12f*core,1,strength*glow);
                V(f*radius,k==0?0:top,0);
                V(f*radius,k==0?top:0,0);
            }
        }
        glEnd();glPopMatrix();
        for(int i=0;i<16;i++)
        {
            float a=i*2.4f+flight*.46f,r=radius*(.75f+(i%5)*.12f);
            float x=Cos(a)*r,z=Sin(a)*r;
            float y=(flight*5+i*1.77f)%22;
            if(y>top)continue;
            if(Math.Abs(y-Height)<2)continue;
            float end=Math.Min(top,y+.8f+(i%3));
            Color(i%4==0?Sun:0xa7fff9,1,.63f*strength);
            glBegin(Quads);
            Quad(x-.012f,y,z,x+.012f,y,z,x+.012f,end,z,x-.012f,end,z);
            glEnd();
        }
    }

    void DrawAscent()
    {
        glPushMatrix();glTranslatef(Town.Exit.X,0,Town.Exit.Z);
        glEnable(Blend);glDepthMask(0);
        float alpha=1-Ease(4.92f,6.18f,flight);
        for(int i=0;i<3;i++)
        {
            float t=Ease(i*.16f,.96f+i*.16f,flight);
            if(t<1)Ring(0,.14f,0,1.2f+7*t,.13f*(1-t),i==1?Sun:Aether,1-t,96);
        }
        LightColumn(alpha);
        glBlendFunc(0x0302,1);
        for(int i=0;i<3;i++)
        {
            glBegin(0x0008);
            for(int j=0;j<=160;j++)
            {
                float y=j*.15f,a=i*Tau/3+y*1.41f-flight*3.6f;
                float r=1.34f+.29f*Sin(y*1.6f-flight*2);
                float f=Ease(y*.016f,y*.016f+.38f,flight)*alpha*(1-.78f*Ease(0,1.2f,flight)*Ease(0,.6f,2-Math.Abs(y-Height-1)));
                Color(i==0?Sun:Aether,1,f*.66f);
                V(r*Cos(a),y,r*Sin(a));
                Color(i==0?Sun:Aether,1,0);
                V(r*Cos(a),y+.21f,r*Sin(a));
            }
            glEnd();
        }
        for(int i=0;i<96;i++)
        {
            float y=(i*1.86f+flight*(2.6f+i%4))%21;
            float a=i*2.4f+flight*.64f,r=.88f+(i%13)*.14f;
            Glint(Cos(a)*r,y,Sin(a)*r,.04f+.017f*(i%4),i%3==0?Sun:Aether,
                  alpha*Ease(.15f,1,flight)*(.65f+.32f*Sin(i+flight*5)),shotYaw,shotPitch);
        }
        float burst=Ease(4.39f,6.42f,flight);
        if(burst>0&&burst<1)
        {
            for(int i=0;i<90;i++)
            {
                float a=i*2.4f,r=burst*(2+i%7);
                Glint(r*Cos(a),14.05f+burst*(i%15-6),r*Sin(a),.16f*(1-burst),i%2==0?Sun:Aether,
                    1-burst,shotYaw,shotPitch);
            }
        }
        float flash=Ease(4.33f,4.68f,flight)*(1-Ease(4.69f,5.36f,flight));
        if(flash>0)Glint(0,Math.Min(Height,14.2f)+1,0,flash*2.34f,Sun,flash,shotYaw,shotPitch);
        glBlendFunc(0x0302,0x0303);glDepthMask(1);glDisable(Blend);glPopMatrix();
    }

    void FinishFrame()
    {
        Projection(1,1,-1,1);glDisable(Depth);glEnable(Blend);
        float flare=.32f*Ease(0,.18f,flight)*(1-Ease(.18f,.75f,flight))
            +.46f*Ease(4.42f,4.68f,flight)*(1-Ease(4.68f,5.4f,flight));
        Color(0xfffbdf,1,flare);glBegin(Quads);Quad(-1,-1,0,1,-1,0,1,1,0,-1,1,0);glEnd();
        float bar=.19f*Ease(0,.8f,flight)*(1-Ease(5.8f,FlightEnd,flight));
        Color(0x080b17);glBegin(Quads);
        Quad(-1,1,0,1,1,0,1,1-bar,0,-1,1-bar,0);
        Quad(-1,-1,0,1,-1,0,1,-1+bar,0,-1,-1+bar,0);
        glEnd();glDisable(Blend);
    }

    void DrawDeparture(Size size,bool updateHud)
    {
        DrawSky();FlightCamera(size);
        glEnable(Depth);glEnable(0x0B60);
        if(flight<4.7f)town.DrawMap(map,Town.Exit,60,60,wind);
        town.DrawCaches(wind);
        if(flight<4.7f)town.DrawWeather(Town.Exit,60,60,wind,shotYaw,shotPitch);
        glDisable(0x0B60);
        if(flight<.86f)DrawPortal();
        glEnable(Blend);glDepthMask(0);
        Disc(Town.Exit.X,.11f,Town.Exit.Z,1.78f,1.78f,0x25bbca,.62f);
        Ring(Town.Exit.X,.12f,Town.Exit.Z,1.72f,.08f,0xc7ffff,.97f);
        Ring(Town.Exit.X,.13f,Town.Exit.Z,1.21f,.05f,Sun,.92f);
        glDepthMask(1);glDisable(Blend);
        if(flight<.5f)DrawGathering(ChargeDuration+flight,1-Ease(0,.5f,flight));
        if(Dissolve<1)DrawWizard();
        DrawAscent();
        FinishFrame();
        ResolveScene(size);
        if(pause||won)DrawHud(size,updateHud);
    }
    void VerifyWavesStopped()
    {
        int count=enemies.Count,wave=waveNumber;
        float saved=clock;
        for(int i=0;i<10;i++){clock=nextWave+60*i;TickReinforcements();}
        clock=saved;
        if(enemies.Count!=count||waveNumber!=wave)throw new Exception("Late wave during gate event");
    }

    void VerifyDeparture()
    {
        if(extraction<=0)throw new Exception("Missing charge");
        player=Town.Exit+new P(0,2.1f);
        Step(.04f,new P(),false,false,false,false);
        if(extraction>0||departing)throw new Exception("Interrupted charge");
        player=Town.Exit;
        for(int i=0;i<54;i++)Step(.04f,new P(),false,false,false,i==0);
        if(!departing||won)throw new Exception("Ascent start");
        pause=true;float stamp=flight;
        TickDeparture(.04f);
        if(flight!=stamp)throw new Exception("Pause during flight");
        pause=false;
        float finalTime=elapsed;
        for(int i=0;i<130;i++)Step(.04f,new P(1,0),true,true,true,true);
        if(Dissolve!=1||won||elapsed!=finalTime||(player-Town.Exit).Length>.01f)
            throw new Exception("Disappearance or flight controls");
        for(int i=0;i<50;i++)TickDeparture(.04f);
        if(!won)throw new Exception("Missing victory after ascent");
    }

    void VerifyDepartureFrames(Size size,Point mouse)
    {
        HurtEnemy(warden,100);
        camera=player=Town.Exit+new P(-.64f,.75f);
        string stem=Path.Combine(Path.GetDirectoryName(preview)??"",Path.GetFileNameWithoutExtension(preview));
        string[] names={"gather","column","orbit","lift","sky","vanish","after","won"};
        float[] times={1.6f,2.69f,3.81f,4.94f,6.22f,6.78f,7.51f,9.2f};
        int shot=0;
        for(int i=0;i<560&&shot<times.Length;i++)
        {
            Step(1f/60,new P(),false,false,false,i==0);
            wind+=1f/60;
            if(i/60f<times[shot])continue;
            Draw(size,mouse,true);
            Screenshot(size.Width,size.Height,stem+"-"+names[shot++]+".png");
        }
    }
}
