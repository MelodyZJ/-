using System;
using System.Collections.Generic;

internal sealed partial class Town
{
    internal static readonly Solid[] MapBuildings={
        new Solid(-8.6f,-8.6f,5.7f,4.7f,0),new Solid(7.6f,-7.9f,6.8f,4.7f,0),
        new Solid(20,-13.8f,6.3f,4.9f,0),new Solid(-19,-15.4f,5,4.7f,0),
        new Solid(-15.2f,10.6f,5.4f,4.4f,0),new Solid(17,7.1f,5.1f,4.4f,0),
        new Solid(10.5f,20.1f,5.6f,4.7f,0),new Solid(-10,-36,5.5f,4.2f,0),
        new Solid(-37.8f,-7.4f,6.2f,5.8f,0),new Solid(-35.6f,11.3f,6.4f,5.1f,0),
        new Solid(32.3f,-7.7f,5.8f,4.5f,0),new Solid(-10,35.5f,5.1f,4.1f,0)
    };

    // Bounds in world space, including the outer edge of the kerb.
    const float Kerb=2.65f+.45f/2;
    internal const float OrchardLeft=Kerb+.325f, OrchardRight=17.75f,
        OrchardWidth=OrchardRight-OrchardLeft, OrchardX=(OrchardLeft+OrchardRight)/2,
        FirstTree=OrchardX-2*2.82f;
    const float WestWidth=13.5f-Kerb, EastWidth=OrchardRight-Kerb;
    void Outskirts()
    {
        Paving(-35.6f,5.7f,12,4.2f);
        Paving(33.5f,4.9f,7.0f,3.0f);
        Paving(-8.5f,31,11.1f,3.1f);
        Paving(37.7f,24.3f,8.4f,7.1f);
        Ground(37.7f,14.6f,2.25f,16,0xd8c49e,.038f);
        Ground(28.5f,14.6f,17.8f,1.9f,0xd8c49e,.039f);
        Ground(-Kerb-WestWidth/2,-33.8f,WestWidth,2.1f,0xd7c49b,.030f);
        Ground(Kerb+EastWidth/2,-34.58f,EastWidth,1.9f,0xd7c49b,.031f);
        Ground(OrchardX,-36,OrchardWidth,12.4f,0xa4bc81,.019f);
        Ground(25.5f,-34,11.7f,14,0xa8c28a,.020f);

        House(-10,-36,5.5f,4.2f,0xf3dca9,0xae746c,false);
        House(-35.6f,11.3f,6.4f,5.1f,0xf2d6b7,0x7e91a4,true);
        House(32.3f,-7.7f,5.8f,4.5f,0xe9ddbc,0x6e918a,false);
        House(-10,35.5f,5.1f,4.1f,0xe9cead,0x9a788d,false);
        Glasshouse(-37.8f,-7.4f);
        Paving(-36.2f,-3.95f,10.4f,2.1f);
        for(int i=0;i<5;i++)
        {
            Planter(-40.2f+i*1.76f,-3.65f,1.42f);
            Planter(-40.2f+i*1.76f,8.03f,1.26f);
        }
        Fence(-36.6f,-11.8f,11); Fence(-9,38.7f,8.7f);
        Fence(OrchardX,-42,OrchardWidth); Fence(OrchardX,-30.2f,OrchardWidth);
        for(int row=0;row<3;row++)
            for(int i=0;i<5;i++)
            {
                float x=FirstTree+i*2.82f,z=-39.8f+row*3.48f;
                Disc(x,.028f,z,.91f,.73f,0xb0b180);
                Tree(x,z,.70f+((i*7+row)%4)*.08f,(i+row)%3==1);
                for(int j=0;j<3;j++)Flowers(x-.59f+j*.5f,z+.46f,0xffd4a8);
            }
        Pond(32.0f,16.8f);
        Lamp(34.6f,4.2f);Lamp(38.9f,13.6f);Lamp(34.45f,26.6f);Lamp(41.5f,25.9f);
        Lamp(-35.5f,4.0f);Lamp(-3.5f,-34);Lamp(-3.3f,31);
        Bench(-39.6f,4.9f);Bench(30.4f,12.6f);Bench(40.55f,27.1f);Bench(-12.5f,32);
    }

    readonly List<Solid> canopies=new List<Solid>();
    readonly List<Solid> clearings=new List<Solid>{
        new Solid(13,15,13,1.6f,0),new Solid(19.5f,7.4f,1.7f,15,0),
        new Solid(37.7f,14.6f,2.25f,16,0),new Solid(28.5f,14.6f,17.8f,1.9f,0),
        new Solid(-Kerb-WestWidth/2,-33.8f,WestWidth,2.1f,0),new Solid(Kerb+EastWidth/2,-34.58f,EastWidth,1.9f,0),
        new Solid(8,8,10,7,0),new Solid(OrchardX,-36,OrchardWidth,12.4f,0)
    };

    bool Meadow(P p,float r)
    {
        if(Math.Abs(p.X)<2.85f+r||Math.Abs(p.Z)<3.6f+r||Blocks(p,r))return false;
        foreach(var area in clearings)if(area.At(p,r))return false;
        foreach(var box in Caches)if((box.At-p).Length<r+1.5f)return false;
        foreach(var crown in canopies)
            if((p-new P(crown.X,crown.Z)).Length<crown.W*.5f+r)return false;
        return true;
    }

    void Groves()
    {
        // Retain the cultivated orchard. Elsewhere plant small, irregular groups.
        for(int i=0;i<112;i++)
        {
            P centre=new P(R(100)-50,R(100)-50);
            bool blossom=R(1)<.23f;
            int count=2+rng.Next(4);
            for(int j=0;j<count;j++)
            {
                float angle=R(Tau),s=.72f+R(.52f);
                P p=centre+new P(Cos(angle),Sin(angle))*(j==0?0:2.7f+R(3.6f));
                if(!Meadow(p,1.36f*s+.45f))continue;
                Tree(p.X,p.Z,s,blossom&&j%3!=2);
            }
        }
        for(int i=0;i<360;i++)
        {
            P p=new P(R(104)-52,R(104)-52);
            if(p.Length>28&&Meadow(p,.45f))Flowers(p.X,p.Z,i%2==0?0xffedb0:0xeaa3aa);
        }
    }

    void Forest()
    {
        // Continue the roads beyond the playable area and mark the boundary.
        for(int direction=0;direction<4;direction++)
        {
            glPushMatrix();glRotatef(direction*90,0,1,0);
            float width=direction%2==0?4.15f:5.5f;
            Ground(0,Edge+27,width+1.6f,54,0xd8d2ad,.014f);
            Ground(0,Edge+27,width,54,0x808c8c,.027f);
            for(int i=3;i<54;i+=3)Ground(0,Edge+i,.09f,1.1f,0xe9d78d,.031f);
            for(int side=-1;side<=1;side+=2)
                Box(side*width*.38f,0,Edge,.14f,.94f,.18f,0x586370);
            for(int i=-5;i<=5;i++)
                Box(i*width/11,.54f,Edge,width/11,.26f,.15f,i%2==0?0xfff1cd:0xd56349);
            glPopMatrix();
        }
        // Random spacing with a minimum trunk separation keeps sight lines uneven.
        var trees=new List<P>();
        for(int i=0;i<10500;i++)
        {
            P p=new P(R(164)-82,R(164)-82);
            float depth=Math.Max(Math.Abs(p.X),Math.Abs(p.Z))-Edge;
            if(depth<.25f||Math.Abs(p.X)<5.3f||Math.Abs(p.Z)<6.1f)continue;
            bool close=false;
            foreach(P other in trees)
            {
                float dx=p.X-other.X,dz=p.Z-other.Z;
                if(dx*dx+dz*dz<4.84f){close=true;break;}
            }
            if(close)continue;
            trees.Add(p);
            Pine(p.X,p.Z,(depth<3?.88f:1.04f)+R(.47f));
        }
    }

    void Pine(float x,float z,float s)
    {
        if(Stage(x,z,11,()=>Pine(x,z,s),.022f))return;
        // Match the town's light direction. Fade the crown all the way to the grass.
        glPushMatrix();
        glTranslatef(x,.076f,z);
        glRotatef(-37,0,1,0);
        glScalef(s,1,s);
        SoftDisc(.08f,0,0,.54f,.42f,.26f);
        glEnable(Blend);glDepthMask(0);
        glBegin(Fan);
        Color(0x304363,1,.25f);V(2.65f,0,0);
        Color(0x304363,1,0);
        for(int i=0;i<=20;i++)
        {
            float a=Tau*i/20;
            V(2.65f+2.76f*Cos(a),0,1.88f*Sin(a));
        }
        glEnd();glDepthMask(1);glDisable(Blend);
        glPopMatrix();
        Frustum(x,0,z,.32f*s,.18f*s,3.35f*s,0x956040,8);
        Frustum(x,2.76f*s,z,1.52f*s,0,2.63f*s,0x38765a,9);
        Frustum(x,3.83f*s,z,1.25f*s,0,2.34f*s,0x509461,9);
        Frustum(x,4.89f*s,z,.87f*s,0,2.04f*s,s>1.21f?0x77ac65:0x92be71,9);
    }

    void Glasshouse(float x,float z)
    {
        if(Stage(x,z,7,()=>Glasshouse(x,z))){Wall(x,z,6.34f,5.98f,2.6f);return;}
        Shadow(x,z,3.12f,2.70f,.076f,3.2f);
        Box(x,.018f,z,6.45f,.16f,5.96f,0xb6a991);
        Box(x,.178f,z,6.2f,.25f,5.75f,0xdad7b4);
        Box(x,.43f,z,6.10f,1.51f,5.62f,0x9abfb0);
        glPushMatrix();glTranslatef(x,0,z);Roof(5.9f,5.3f,1.86f,0x88aaa2);glPopMatrix();
        for(int i=0;i<8;i++)
        {
            float px=x-2.94f+i*.84f;
            Box(px,.42f,z+2.83f,.11f,1.57f,.09f,0xe0dec3);
            Box(px,1.53f,z+2.875f,.76f,.29f,.03f,0xb4d1bf);
        }
        Box(x,.52f,z+2.87f,6.2f,.12f,.09f,0xdde2c8);
        Box(x,1.47f,z+2.87f,6.2f,.086f,.09f,0xdde2c8);
        Box(x,.43f,z+2.94f,.91f,1.53f,.10f,0x6e9790);
        Box(x,.51f,z+3.0f,.74f,1.31f,.06f,0xa2bbad);
        Box(x,.19f,z+3.18f,1.50f,.18f,.66f,0xd8c4a9);
        Wall(x,z,6.34f,5.98f,2.6f);
    }

    void Pond(float x,float z)
    {
        pond=new P(x,z);
        Disc(x,.050f,z,4.10f,3.20f,0xc7c59c,1,42);
        Disc(x,.056f,z,3.84f,2.93f,0x7fb1b4,1,42);
        Disc(x,.059f,z,3.17f,2.35f,0x8fc1bd,1,42);
        Disc(x-.25f,.063f,z-.24f,2.20f,1.60f,0x99c9bf,1,42);
        for(int i=0;i<10;i++)
        {
            float a=i*Tau/10f,px=x+Cos(a)*3.66f,pz=z+Sin(a)*2.77f;
            Orb(px,.13f,pz,.26f,.15f,.19f,0xccc3a3,9,5);
            if(i%3==1)Flowers(px+.28f,pz+.15f,0xf0d891);
            if(i==0||i==4||i==7)
            {
                Disc(x+Cos(a)*2.4f,.073f,z+Sin(a)*1.91f,.31f,.23f,0x7ab384);
                Orb(x+Cos(a)*2.4f,.12f,z+Sin(a)*1.91f,.13f,.083f,.13f,0xf1bdc9,8,5);
            }
        }
        Wall(x,z,6.4f,3.6f,.12f);Wall(x,z,4.7f,5.12f,.12f);
        Wall(x,z,7.2f,1.6f,.12f);
    }
}

