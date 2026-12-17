using System;
using System.Collections.Generic;


internal struct P
{
    internal float X,Z;
    internal P(float x,float z){X=x;Z=z;}
    internal float Length {get{return (float)Math.Sqrt(X*X+Z*Z);}}
    internal P Unit {get{float len=Length;return len>.0001f?this*(1/len):new P();}}
    public static P operator +(P a,P b){return new P(a.X+b.X,a.Z+b.Z);}
    public static P operator -(P a,P b){return new P(a.X-b.X,a.Z-b.Z);}
    public static P operator *(P a,float b){return new P(a.X*b,a.Z*b);}
}
internal sealed class Solid
{
    internal float X,Z,W,D,Height;
    internal Solid(float x,float z,float w,float d,float height){X=x;Z=z;W=w;D=d;Height=height;}
    internal bool Vaultable;

    // Clip the roll segment against the obstacle expanded by the player's radius.
    static bool ClipAxis(float offset,float delta,float extent,ref float enter,ref float exit)
    {
        if(Math.Abs(delta)<.00001f)return Math.Abs(offset)<extent;
        float a=(-extent-offset)/delta,b=(extent-offset)/delta;
        enter=Math.Max(enter,Math.Min(a,b));
        exit=Math.Min(exit,Math.Max(a,b));
        return enter<exit;
    }
    internal bool Crosses(P start,P travel,float radius)
    {
        float enter=0,exit=1;
        return ClipAxis(start.X-X,travel.X,W/2+radius,ref enter,ref exit)
            && ClipAxis(start.Z-Z,travel.Z,D/2+radius,ref enter,ref exit);
    }
    internal bool At(P p,float r){return Math.Abs(p.X-X)<W/2+r&&Math.Abs(p.Z-Z)<D/2+r;}
}
internal sealed class Cache
{
    internal P At;
    internal bool Open;
    internal Cache(float x,float z){At=new P(x,z);}
}
internal sealed partial class Town : G
{
    internal const float Edge=54;
    internal static readonly P Start=new P(0,2.9f), Exit=new P(37.7f,24.3f);
    internal readonly Cache[] Caches={
        new Cache(11,11),new Cache(-17,-13),new Cache(14,-5),
        new Cache(-9,-33.3f),new Cache(-39.2f,-3.2f),new Cache(39.2f,22.1f)
    };
    internal readonly List<Solid> Walls=new List<Solid>();
    readonly Random rng=new Random(4721);
    float R(float max){return (float)rng.NextDouble()*max;}
    // Expand bins once for the largest common query, including star placement.
    const float Padding=1.7f;
    const int Bins=27;
    readonly List<Solid>[] nearby=new List<Solid>[Bins*Bins];
    bool indexed;
    static int Bin(float x){return Math.Max(0,Math.Min(Bins-1,(int)((x+Edge)*(Bins/(2*Edge)))));}
    void IndexWalls()
    {
        for(int i=0;i<nearby.Length;i++)nearby[i]=new List<Solid>();
        foreach(var wall in Walls)
        {
            float dx=wall.W/2+Padding,dz=wall.D/2+Padding;
            for(int z=Bin(wall.Z-dz);z<=Bin(wall.Z+dz);z++)
            for(int x=Bin(wall.X-dx);x<=Bin(wall.X+dx);x++)
                nearby[z*Bins+x].Add(wall);
        }
        indexed=true;
    }
    internal bool Blocks(P p,float radius,float height=0)
    {
        if(Math.Abs(p.X)>Edge-radius||Math.Abs(p.Z)>Edge-radius)return true;
        var candidates=indexed&&radius<=Padding?nearby[Bin(p.Z)*Bins+Bin(p.X)]:Walls;
        foreach(var wall in candidates) if(wall.Height>=height&&wall.At(p,radius))return true;
        return false;
    }
    internal float VaultHeight(P start,P travel,float radius)
    {
        if(Blocks(start+travel,radius+.01f))return 0;
        float highest=0;
        foreach(var wall in Walls)
        {
            if(!wall.Crosses(start,travel,radius))continue;
            if(!wall.Vaultable)return 0;
            highest=Math.Max(highest,wall.Height);
        }
        return highest;
    }
    sealed class MapPart
    {
        internal P At;
        internal float Radius,Flex;
        internal bool Blossom;
        internal Action Geometry;
        internal uint List;
    }
    readonly List<MapPart> mapParts=new List<MapPart>();
    readonly List<MapPart> leafyTrees=new List<MapPart>();
    bool stageParts,compileParts;

    bool Stage(float x,float z,float radius,Action geometry,float flex=0,bool leafy=false,bool blossom=false)
    {
        if(!stageParts)return false;
        var part=new MapPart{At=new P(x,z),Radius=radius,Geometry=geometry,Flex=flex,Blossom=blossom};
        mapParts.Add(part);
        if(leafy)leafyTrees.Add(part);
        return true;
    }
    void Wall(float x,float z,float w,float d,float h,bool vaultable=false)
    {
        if(!compileParts)Walls.Add(new Solid(x,z,w,d,h){Vaultable=vaultable});
    }
    internal void DrawMap(uint ground,P camera,float visibleX,float visibleZ,float time)
    {
        glCallList(ground);
        foreach(var part in mapParts)
            if(Math.Abs(camera.X-part.At.X)<visibleX+part.Radius&&Math.Abs(camera.Z-part.At.Z)<visibleZ+part.Radius)
            {
                if(part.Flex>0)DrawWindblownTree(part,time);
                else glCallList(part.List);
            }
    }
    uint tileTexture;
    internal uint Build()
    {
        tileTexture=CreateTileTexture();
        uint list=glGenLists(1);
        stageParts=true;
        glNewList(list,0x1300);
        // Smaller tiles keep the distance fog continuous in the low-angle exit shot.
        for(int z=-120;z<120;z+=8)for(int x=-120;x<120;x+=8)
            Ground(x+4,z+4,8,8,0xbad398,-.01f);
        for(int z=-46;z<46;z+=2)for(int x=-46;x<46;x+=2)
        {
            int[] greens={0xb9d397,0xbdd598,0xb6d198,0xbcd498,0xb8d298,0xbcd69b,0xb5d098,0xbad398};
            Ground(x+1,z+1,2,2,greens[rng.Next(greens.Length)],0);
        }
        Ground(0,0,5.7f,Edge*2,0xd8d2ad,.014f);
        Ground(0,0,Edge*2,7.2f,0xd8d2ad,.016f);
        Ground(0,0,4.15f,Edge*2,0x808c8c,.027f);
        Ground(0,0,Edge*2,5.5f,0x808c8c,.029f);
        for(int i=-51;i<=51;i+=3)
        {
            if(Math.Abs(i)>4)
            {
                Ground(0,i, .09f,1.1f,0xe9d78d,.031f);
                Ground(i,0,1.1f,.09f,0xe9d78d,.031f);
            }
        }
        for(int i=-53;i<=53;i++)
        {
            if(Math.Abs(i)>3)
            {
                Ground(-2.65f,i,.45f,.94f,0xe6ddbe,.035f); Ground(2.65f,i,.45f,.94f,0xe0d8b8,.035f);
                Ground(i,3.38f,.94f,.44f,0xe6ddbe,.035f); Ground(i,-3.38f,.94f,.44f,0xe0d8b8,.035f);
            }
        }
        // Each crossing spans the full carriageway, just beyond the junction.
        for(int side=-1;side<=1;side+=2)
        {
            for(int i=-4;i<=4;i++)
                Ground(i*.46f,side*3.45f,.25f,1.12f,0xfff2d8,.052f);
            for(int i=-5;i<=5;i++)
                Ground(side*2.86f,i*.49f,1.12f,.27f,0xfff2d8,.052f);
        }
        Paving(-8,7.9f,8.5f,7.2f); Paving(7,-5.0f,7.9f,3.0f);
        Paving(-8.2f,-4.6f,8.1f,2.4f); Paving(19.7f,15.4f,7f,8f);
        Ground(13,15,13,1.6f,0xd3c49a,.018f);
        Ground(19.5f,7.4f,1.7f,15,0xd3c49a,.018f);
        Ground(8,8,10,7,0x9cbe83,.02f);
        Ground(-14,16,10,8,0xa2c186,.02f);
        for(int i=0;i<540;i++)
        {
            float x=R(59)-29.5f,z=R(59)-29.5f;
            if(Math.Abs(x)<3||Math.Abs(z)<3.8f)continue;
            if((Math.Abs(x+8)<5&&z>4&&z<12)||(Math.Abs(x-20)<4&&Math.Abs(z-15)<5))continue;
            if(i%6==0) Flowers(x,z,i%2==0?0xffe5a5:0xf29393);
            else Ground(x,z,.12f+R(.28f),.08f+R(.18f),i%2==0?0xa5c58c:0xc5dca0,.013f);
        }
        House(-8.6f,-8.6f,5.7f,4.7f,0xf3dfad,0x6b8d8e,false);
        House(7.6f,-7.9f,6.8f,4.7f,0xf1ce9b,0xbe6463,true);
        House(20,-13.8f,6.3f,4.9f,0xcce0cb,0x60878a,false);
        House(-19,-15.4f,5.0f,4.7f,0xf2ccae,0xad707f,false);
        House(-15.2f,10.6f,5.4f,4.4f,0xf0dec2,0x658c85,false);
        House(17,7.1f,5.1f,4.4f,0xf2d69f,0x9d758f,false);
        House(10.5f,20.1f,5.6f,4.7f,0xdce3bf,0xb46762,false);

        Fountain(-8.3f,8.2f);
        Bench(-10.8f,5.8f); Bench(-5.5f,9.8f); Bench(18.6f,17);
        Lamp(-3.4f,-4); Lamp(3.35f,4.2f); Lamp(3.4f,-3.8f);
        Lamp(-12.8f,3.8f); Lamp(13,3.85f); Lamp(19.1f,13.7f); Lamp(22,15);
        Planter(-5.1f,-6.3f,1.3f); Planter(4.7f,-5.9f,1.35f); Planter(10.2f,-5.9f,1.2f);
        Planter(-11,9.0f,1.6f); Planter(-5.5f,6,1.2f);
        Car(-7.1f,-1.6f,90,0xe9b451); Car(13.8f,1.63f,90,0x75a4a2);
        Car(-1.04f,13.7f,0,0xd68275);
        for(int i=0;i<14;i++)
        {
            float x=(i*7.41f)%50-25, z=(i%2==0?-1:1)*2.69f;
            if(Math.Abs(x)<3.6f)continue;
            Ground(x,z,.32f,.24f,0x626f72,.069f);
            for(int j=-1;j<=1;j++)Ground(x+j*.085f,z,.025f,.19f,0x9aa5a0,.073f);
        }
        for(int i=0;i<45;i++)
        {
            float x=R(55)-27.5f,z=R(3.8f)-1.9f;
            Ground(x,z,.20f+R(.2f),.12f+R(.22f),i%4==0?0x879493:0x84908e,.034f);
        }
        Fence(6.2f,6.1f,4); Fence(9,6.1f,1.35f); Fence(-17.6f,15,5.6f);
        Fence(-10,-12.4f,9); Fence(9.8f,-11.8f,7);
        for(int row=0;row<3;row++)
        {
            float z=7.3f+row*.94f;
            Box(7.3f,.02f,z,4.6f,.16f,.68f,0xa27150);
            Box(7.3f,.18f,z,4.42f,.043f,.53f,0x775537);
            for(int i=0;i<9;i++)
            {
                float x=5.35f+i*.48f;
                Orb(x,.33f,z,.16f,.15f,.15f,0xd79052,8,4);
                Orb(x,.49f,z,.09f,.10f,.13f,0x6c9c68,7,4);
            }
        }
        Wall(7.3f,8.24f,4.6f,2.56f,.23f,true);
        for(int i=0;i<24;i++)
        {
            float x=4+i*.24f; Ground(x,-2.2f,.09f,.55f,0x9ba499,.04f);
        }
        Outskirts();
        Groves();
        Forest();
        PortalFrame();
        glEndList();
        stageParts=false;compileParts=true;
        foreach(var part in mapParts)
        {
            part.List=glGenLists(1);
            glNewList(part.List,0x1300);part.Geometry();glEndList();
            part.Geometry=null;
        }
        compileParts=false;
        IndexWalls();
        return list;
    }
    void Paving(float x,float z,float w,float d)
    {
        clearings.Add(new Solid(x,z,w,d,0));
        int nx=(int)Math.Ceiling(w/.7),nz=(int)Math.Ceiling(d/.7);
        int[] stones={0xe0d3b6,0xe8dac0,0xd7cab4,0xded0b4};
        // Both sides of each seam use identical coordinates. The texture supplies the grout.
        const float height=.049f;
        glBindTexture(Texture,tileTexture);
        glEnable(Texture);
        glBegin(Quads);
        for(int j=0;j<nz;j++)
        {
            float near=z-d/2+j*d/nz,far=z-d/2+(j+1)*d/nz;
            for(int i=0;i<nx;i++)
            {
                float left=x-w/2+i*w/nx,right=x-w/2+(i+1)*w/nx;
                Color(stones[rng.Next(stones.Length)]);
                glTexCoord2f(0,0);V(left,height,near);
                glTexCoord2f(1,0);V(right,height,near);
                glTexCoord2f(1,1);V(right,height,far);
                glTexCoord2f(0,1);V(left,height,far);
            }
        }
        glEnd();glDisable(Texture);
    }
    void Flowers(float x,float z,int c)
    {
        float z0=R(.18f),h0=R(.12f),z1=R(.18f),h1=R(.12f),z2=R(.18f),h2=R(.12f);
        if(Stage(x,z,.67f,()=>FlowerGeometry(x,z,c,z0,h0,z1,h1,z2,h2)))return;
        FlowerGeometry(x,z,c,z0,h0,z1,h1,z2,h2);
    }
    void FlowerGeometry(float x,float z,int c,float z0,float h0,float z1,float h1,float z2,float h2)
    {
        for(int i=0;i<3;i++)
        {
            float a=x+(i-1)*.13f,b=z+(i==0?z0:i==1?z1:z2),y=.09f+(i==0?h0:i==1?h1:h2);
            Frustum(a,.015f,b,.018f,.012f,y,0x679562,5);
            Orb(a,y,b,.067f,.045f,.067f,c,6,4);
            Disc(a,y+.044f,b,.023f,.023f,0xffeeb7,1,7);
        }
    }
    // Project each crown lobe along the same sunlight direction as the houses.
    // A single silhouette keeps overlapping lobes from darkening one another.
    static readonly P[] CrownOutline=BuildCrownOutline();
    static P[] BuildCrownOutline()
    {
        P[] outline=new P[48];
        float[,] lobes={{-.47f,1.93f,.03f,.81f,.80f,.75f},
                        {.56f,1.97f,-.10f,.76f,.76f,.72f},
                        {0,2.11f,.37f,.87f,.77f,.76f},
                        {-.14f,2.72f,-.08f,.92f,.78f,.81f}};
        for(int i=0;i<outline.Length;i++)
        {
            float a=Tau*i/outline.Length;
            P ray=new P(Cos(a),Sin(a));
            float far=0;
            for(int j=0;j<4;j++)
            {
                float dx=lobes[j,0]+.68f*lobes[j,1]-1.43f;
                float dz=lobes[j,2]+.52f*lobes[j,1]-1.10f;
                float h=lobes[j,4]*lobes[j,4];
                float xx=lobes[j,3]*lobes[j,3]+.68f*.68f*h;
                float zz=lobes[j,5]*lobes[j,5]+.52f*.52f*h;
                float xz=.68f*.52f*h;
                float A=zz*ray.X*ray.X+xx*ray.Z*ray.Z-2*xz*ray.X*ray.Z;
                float B=ray.X*(zz*dx-xz*dz)+ray.Z*(xx*dz-xz*dx);
                float D=zz*dx*dx+xx*dz*dz-2*xz*dx*dz-(xx*zz-xz*xz);
                float disc=B*B-A*D;
                if(disc>=0)far=Math.Max(far,(B+(float)Math.Sqrt(disc))/A);
            }
            outline[i]=ray*far;
        }
        return outline;
    }
    static void TreeShadow()
    {
        SoftDisc(0,.078f,0,.46f,.39f,.42f);
        glEnable(Blend);glDepthMask(0);
        glBegin(Quads);
        Color(0x304363,1,.35f);
        V(-.12f,.079f,.16f);V(.12f,.079f,-.16f);
        Color(0x304363,1,0);
        V(1.06f,.079f,.62f);V(.84f,.079f,.85f);
        glEnd();
        glPushMatrix();glTranslatef(1.43f,.078f,1.10f);
        glBegin(Fan);Color(0x304363,1,.38f);V(0,0,0);
        for(int i=0;i<=CrownOutline.Length;i++)
        {
            P p=CrownOutline[i%CrownOutline.Length]*.80f;
            Color(0x304363,1,.30f);V(p.X,0,p.Z);
        }
        glEnd();glBegin(Quads);
        for(int i=0;i<CrownOutline.Length;i++)
        {
            P a=CrownOutline[i],b=CrownOutline[(i+1)%CrownOutline.Length];
            Color(0x304363,1,.30f);V(a.X*.80f,0,a.Z*.80f);V(b.X*.80f,0,b.Z*.80f);
            Color(0x304363,1,0);V(b.X*1.12f,0,b.Z*1.12f);V(a.X*1.12f,0,a.Z*1.12f);
        }
        glEnd();glPopMatrix();glDepthMask(1);glDisable(Blend);
    }
    void Tree(float x,float z,float s,bool pink)
    {
        if(stageParts)canopies.Add(new Solid(x,z,2.6f*s,2.6f*s,0));
        if(Stage(x,z,3.9f*s,()=>Tree(x,z,s,pink),.049f,true,pink)){Wall(x,z,.44f*s,.44f*s,1.6f*s);return;}
        glPushMatrix(); glTranslatef(x,0,z); glScalef(s,1,s);
        TreeShadow();
        glScalef(1,s,1);
        Frustum(0,.01f,0,.23f,.15f,1.72f,0x896b56,9);
        int c=pink?0xdb9195:0x79ad75,k=pink?0xf0aca2:0x95c283;
        Orb(-.47f,1.93f,.03f,.81f,.8f,.75f,c);
        Orb(.56f,1.97f,-.10f,.76f,.76f,.72f,c);
        Orb(0,2.11f,.37f,.87f,.77f,.76f,pink?0xe9a19c:0x86b67c);
        Orb(-.14f,2.72f,-.08f,.92f,.78f,.81f,k);
        for(int i=0;i<4;i++)
        {
            float a=i*1.43f;
            Orb(.71f*Cos(a),2.38f+.19f*Sin(a),.7f*Sin(a),.13f,.105f,.13f,pink?0xf1c0ad:0xa5cb89,8,5);
        }
        glPopMatrix(); Wall(x,z,.44f*s,.44f*s,1.6f*s);
    }
    void House(float x,float z,float w,float d,int wall,int roof,bool shop)
    {
        if(stageParts)chimneys.Add(new P(x-w*.27f,z-d*.16f));
        if(Stage(x,z,Math.Max(w,d)*.75f+3,()=>House(x,z,w,d,wall,roof,shop))){Wall(x,z,w+.15f,d+.14f,2.48f);return;}
        BuildingShadow(x,z,w,d,3.82f);
        glPushMatrix(); glTranslatef(x,0,z);
        float front=d/2, top=2.48f;
        Box(0,.015f,0,w+.24f,.20f,d+.24f,0xb8a78e);
        Box(0,.2f,0,w,top-.2f,d,wall);
        for(int j=0;j<7;j++)
        {
            Box(0,.3f+j*.30f,front+.006f,w,.024f,.026f,Shade(wall,.89f));
            Box(-w/2-.006f,.3f+j*.30f,0,.026f,.024f,d,Shade(wall,.85f));
        }
        Box(-w/2+.10f,.16f,front+.052f,.24f,2.33f,.13f,0xf2e7ce);
        Box(w/2-.10f,.16f,front+.052f,.24f,2.33f,.13f,0xf2e7ce);
        Box(0,2.28f,front+.053f,w,.18f,.14f,0xf3e5c6);
        Roof(w,d,top,roof);
        Box(-w*.27f,3.0f,-d*.16f,.55f,1.10f,.52f,0xab7d6e);
        Box(-w*.27f,4.08f,-d*.16f,.68f,.14f,.65f,0xd4a58e);
        Box(-w*.27f,4.22f,-d*.16f,.37f,.015f,.35f,0x594951);
        float door=shop?1.30f:0;
        Box(door,.22f,front+.055f,1.09f,1.83f,.15f,0x745d57);
        Box(door,.24f,front+.135f,.88f,1.65f,.12f,shop?0x658d88:0x977d82);
        Box(door,1.16f,front+.207f,.62f,.49f,.022f,0x4e7179);
        Box(door,1.40f,front+.22f,.62f,.037f,.02f,0xa5c4b5);
        Orb(door+.29f,.92f,front+.221f,.06f,.06f,.045f,0xf2cf7f,8,5);
        Box(door,.09f,front+.31f,1.31f,.13f,.52f,0xc9b69c);
        Window(shop?-1.11f:-w*.28f,1.08f,front,shop?2.2f:1.07f);
        if(!shop) Window(w*.28f,1.08f,front,1);
        glPushMatrix(); glTranslatef(-w/2-.02f,0,-.1f); glRotatef(-90,0,1,0); Window(0,1.06f,0,1.12f); glPopMatrix();
        if(shop)
        {
            for(int i=0;i<11;i++)
            {
                float left=-2.85f+i*.51f,right=left+.51f;
                Color(i%2==0?0xe08476:0xf6e3b4); glBegin(Quads);
                Quad(left,2.39f,front+.09f,right,2.39f,front+.09f,right,1.97f,front+1.08f,left,1.97f,front+1.08f); glEnd();
                Box((left+right)/2,1.87f,front+1.06f,.51f,.11f,.08f,i%2==0?0xd6796d:0xebd3a1);
            }
            Box(0,2.71f,front+.40f,1.72f,.61f,.16f,0x785a57);
            Box(0,2.77f,front+.50f,1.57f,.48f,.06f,0xffdd96);
            Orb(0,3.0f,front+.548f,.37f,.15f,.05f,0xa56c48);
            for(int i=-1;i<=1;i++) Box(i*.13f,2.99f,front+.599f,.04f,.11f,.013f,0xf1bf75);
        }
        glPopMatrix();
        Wall(x,z,w+.15f,d+.14f,top);
    }
    static int Shade(int c,float a){return ((int)((c>>16&255)*a)<<16)|((int)((c>>8&255)*a)<<8)|(int)((c&255)*a);}
    void Window(float x,float y,float z,float w)
    {
        Box(x,y-.1f,z+.066f,w+.14f,.89f,.15f,0xf4e3bc);
        Box(x,y,z+.15f,w-.11f,.68f,.035f,0x567680);
        Box(x-w*.19f,y+.18f,z+.18f,w*.25f,.43f,.015f,0x88aba8);
        Box(x+w*.2f,y+.35f,z+.18f,w*.25f,.26f,.015f,0x71969a);
        Box(x,y+.31f,z+.185f,w-.08f,.047f,.034f,0xf4e3bc);
        Box(x,y,z+.186f,.045f,.68f,.034f,0xf4e3bc);
        Box(x,y-.12f,z+.16f,w+.25f,.10f,.32f,0xb09680);
    }
    void Roof(float w,float d,float top,int c)
    {
        float x=w/2+.41f,z=d/2+.36f,h=1.43f;
        glBegin(Triangles);
        Color(c,.74f); V(-x,top,-z);V(-x,top,z);V(-x,top+h,0);
        Color(c,.84f); V(x,top,-z);V(x,top,z);V(x,top+h,0); glEnd();
        for(int side=-1;side<=1;side+=2)
        {
            Color(c,.72f); glBegin(Quads);
            Quad(-x,top+.007f,z*side,x,top+.007f,z*side,x,top+h+.008f,0,-x,top+h+.008f,0); glEnd();
            for(int j=0;j<7;j++)
            {
                float t=j/7f,k=(j+1)/7f, zz=z*(1-t)*side,zz2=z*(1-k)*side;
                float y=top+h*t, y2=top+h*k;
                int count=(int)(w/.47f)+2;
                glBegin(Quads);
                for(int i=0;i<count;i++)
                {
                    float l=-x+2*x*i/count,r=-x+2*x*(i+1)/count;
                    float q=(i*11+j*7)%9*.019f;
                    Color(c,(side==1?.87f:1.15f)+q);
                    Quad(l,y+.035f,zz,r-.021f,y+.035f,zz,r-.021f,y2+.023f,zz2,l,y2+.023f,zz2);
                    Color(c,.72f); Quad(l,y+.035f,zz,r-.021f,y+.035f,zz,r-.021f,y-.011f,zz,l,y-.011f,zz);
                }
                glEnd();
            }
            Box(0,top-.066f,z*side,w+.91f,.13f,.14f,Shade(c,.71f));
        }
        Box(0,top+h-.052f,0,w+.94f,.14f,.20f,c);
    }
    void Fountain(float x,float z)
    {
        if(stageParts)fountain=new P(x,z);
        if(Stage(x,z,3,()=>Fountain(x,z))){Wall(x,z,2.46f,2.46f,.47f);return;}
        Shadow(x,z,1.44f,1.44f,.076f,1.15f);
        Frustum(x,.06f,z,1.40f,1.49f,.18f,0xb6ad9d,16);
        Frustum(x,.23f,z,1.43f,1.43f,.20f,0xd8c8ad,16);
        Disc(x,.448f,z,1.27f,1.27f,0x78b6b7);
        Frustum(x,.44f,z,.50f,.34f,.45f,0xc2bda4,12);
        Frustum(x,.89f,z,.32f,.73f,.22f,0xdfd1b1,16);
        Disc(x,1.115f,z,.64f,.64f,0x86c5bc);
        Orb(x,1.22f,z,.23f,.29f,.23f,0xf3e2bf);
        Wall(x,z,2.46f,2.46f,.47f);
    }
    void Bench(float x,float z)
    {
        if(Stage(x,z,1.8f,()=>Bench(x,z))){Wall(x,z,1.64f,.44f,.50f,true);return;}
        Shadow(x,z,.96f,.44f);
        for(int i=-1;i<=1;i+=2)
        {
            Box(x+i*.65f,.02f,z,.11f,.42f,.35f,0x59616b);
            Box(x+i*.65f,.40f,z-.195f,.09f,.44f,.10f,0x59616b);
        }
        for(int i=0;i<3;i++) Box(x,.42f,z+(i-1)*.12f,1.65f,.085f,.105f,0xbf8864);
        for(int i=0;i<2;i++) Box(x,.58f+i*.15f,z-.19f,1.65f,.12f,.075f,0xc78e6b);
        Wall(x,z,1.64f,.44f,.50f,true);
    }
    void Lamp(float x,float z)
    {
        if(Stage(x,z,2.2f,()=>Lamp(x,z))){return;}
        Shadow(x,z,.27f,.25f);
        Frustum(x,.03f,z,.20f,.14f,.21f,0x636970,8);
        Frustum(x,.18f,z,.08f,.058f,1.81f,0x565d66,8);
        Frustum(x,1.99f,z,.15f,.19f,.12f,0x5b6570,8);
        Frustum(x,2.11f,z,.139f,.19f,.31f,0xffdc92,8);
        Frustum(x,2.42f,z,.25f,.06f,.16f,0x667481,8);
    }
    void Planter(float x,float z,float width)
    {
        if(Stage(x,z,width/2+1,()=>Planter(x,z,width))){Wall(x,z,width,.44f,.35f,true);return;}
        Box(x,.01f,z,width,.28f,.43f,0xbd8069);
        Box(x,.26f,z,width+.08f,.075f,.48f,0xda9e7f);
        Box(x,.335f,z,width-.08f,.012f,.31f,0x7c6546);
        for(float i=-width/2+.19f;i<width/2;i+=.25f)
        {
            Orb(x+i,.42f,z,.16f,.16f,.15f,0x75a67a,8,5);
            Orb(x+i,.55f,z+.02f,.09f,.06f,.08f,i>0?0xf2ab9a:0xf4d696,7,4);
        }
        Wall(x,z,width,.44f,.35f,true);
    }
    void Fence(float x,float z,float w)
    {
        if(Stage(x,z,w/2+1.4f,()=>Fence(x,z,w))){Wall(x,z,w,.2f,.88f,true);return;}
        Box(x,.38f,z,w,.09f,.09f,0xdcceb1);
        Box(x,.72f,z,w,.09f,.09f,0xdcceb1);
        int n=(int)(w/.36f);
        for(int i=0;i<=n;i++)
        {
            float a=x-w/2+w*i/n;
            Box(a,.025f,z+.032f,.14f,.95f,.15f,0xeee0bc);
            glPushMatrix();glTranslatef(a,.997f,z+.032f);glRotatef(45,0,1,0);Frustum(0,0,0,.103f,0,.14f,0xf4e6c2,4);glPopMatrix();
        }
        Wall(x,z,w,.2f,.88f,true);
    }
    void Car(float x,float z,float angle,int c)
    {
        const float scale=1.25f;
        const float width=1.43f*scale,length=2.7f*scale;
        Wall(x,z,angle==0?width:length,angle==0?length:width,1.10f*scale);
        if(Stage(x,z,3.3f*scale,()=>Car(x,z,angle,c)))return;
        glPushMatrix();glTranslatef(x,0,z);glRotatef(angle,0,1,0);
        glScalef(scale,scale,scale);
        Shadow(0,0,.82f,1.39f,.076f/scale,1.04f);
        for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2)
        {
            Orb(i*.62f,.26f,j*.78f,.17f,.24f,.23f,0x49505a,10,5);
            Orb(i*.747f,.265f,j*.78f,.046f,.117f,.117f,0xaeb3a8,8,5);
        }
        Box(0,.23f,0,1.38f,.41f,2.64f,c);
        Orb(0,.53f,0,.67f,.28f,1.32f,c,16,6);
        Box(0,.56f,-.05f,1.12f,.43f,1.30f,0x587581);
        Box(0,.98f,-.05f,1.18f,.12f,1.38f,c);
        for(int i=-1;i<=1;i+=2)
        {
            Box(i*.56f,.62f,-.075f,.087f,.36f,.09f,c);
            Orb(i*.47f,.51f,1.27f,.17f,.12f,.077f,0xffdf9d,10,5);
            Orb(i*.48f,.50f,-1.28f,.13f,.09f,.069f,0xf19686,10,5);
        }
        Box(0,.26f,1.33f,1.24f,.11f,.1f,0xe1d8c4);
        glPopMatrix();
    }
    void PortalFrame()
    {
        float x=Exit.X,z=Exit.Z;
        Disc(x,.061f,z,2.19f,2.19f,0x263954,1,64);
        Ring(x,.066f,z,2.16f,.11f,0xe3ad50,1,64);
        Ring(x,.071f,z,1.77f,.05f,0xffda8c,1,64);
        for(int i=0;i<24;i++)
        {
            float a=i*Tau/24;
            Disc(x+Cos(a)*1.91f,.076f,z+Sin(a)*1.91f,.083f,.083f,0xffda8c,1,4);
        }
    }
    internal void DrawCaches(float time)
    {
        foreach(var cache in Caches)
        {
            float x=cache.At.X,z=cache.At.Z;
            Shadow(x,z,.59f,.46f);
            Box(x,.09f,z,1.05f,.43f,.70f,cache.Open?0x93857a:0xcf9b68);
            Box(x,.19f,z+.356f,1.04f,.08f,.03f,0x7c674f);
            for(int i=-1;i<=1;i+=2)
                Box(x+i*.37f,.1f,z+.359f,.095f,.42f,.035f,0x887177);
            if(cache.Open)
            {
                glPushMatrix();glTranslatef(x,.50f,z-.30f);glRotatef(-69,1,0,0);
                Box(0,0,.29f,1.08f,.14f,.65f,0xad9079);glPopMatrix();
            }
            else
            {
                Box(x,.49f,z,1.13f,.16f,.77f,0xb895b8);
                Box(x,.43f,z+.39f,.21f,.18f,.04f,0xf3d89f);
                Orb(x,.93f+Sin(time*3+x)*.08f,z,.085f,.11f,.085f,0xe4c4f1,8,5);
            }
        }
    }
}



