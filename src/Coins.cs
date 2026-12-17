using System;
using System.Collections.Generic;

internal sealed partial class Expedition
{
    readonly List<P> stardust=new List<P>();
    readonly Random scatter=new Random();

    static int Quadrant(P p){return (p.X>0?1:0)+(p.Z>0?2:0);}

    void ScatterStars()
    {
        stardust.Clear();
        RefreshNav();
        int empty=scatter.Next(4);
        var cells=new List<int>[] {new List<int>(),new List<int>(),new List<int>(),new List<int>()};
        for(int i=0;i<navDistance.Length;i++)
        {
            if(navDistance[i]<0)continue;
            P p=CellPoint(i);
            if(Math.Min(Math.Abs(p.X),Math.Abs(p.Z))<6||p.Length<13||
               (p-Town.Exit).Length<5||Math.Max(Math.Abs(p.X),Math.Abs(p.Z))>Town.Edge-4)continue;
            cells[Quadrant(p)].Add(i);
        }
        for(int q=0;q<4;q++)
        {
            if(q==empty)continue;
            var pool=cells[q];
            while(pool.Count>0)
            {
                int index=scatter.Next(pool.Count);
                P p=CellPoint(pool[index]);
                pool[index]=pool[pool.Count-1];pool.RemoveAt(pool.Count-1);
                if(town.Blocks(p,1.65f))continue;
                bool clear=true;
                foreach(var box in town.Caches)if((p-box.At).Length<3)clear=false;
                if(!clear)continue;
                stardust.Add(p);
                break;
            }
        }
    }

    void CollectStars()
    {
        for(int i=stardust.Count-1;i>=0;i--)
        {
            P p=stardust[i];
            if((player-p).Length>1.25f||!ClearSegment(player,p,.06f,0))continue;
            stardust.RemoveAt(i);
            shards++;
            Burst(p,.9f,Gold,18);Play(Sounds.Collect);
            Say(shards==3?"星门已可启动":"拾获星屑  +1");
        }
    }

    void DrawStars()
    {
        foreach(P p in stardust)
        {
            float t=wind*2.6f+p.X;
            Disc(p.X,.091f,p.Z,.68f,.68f,0xffcd46,.32f);
            Ring(p.X,.095f,p.Z,.51f+.06f*Sin(t),.046f,0xfff5a9);
            glPushMatrix();
            glTranslatef(p.X,.96f+.14f*Sin(t),p.Z);
            glRotatef(-Yaw,0,1,0);glRotatef(-Pitch,1,0,0);
            glRotatef(9*Sin(t),0,0,1);
            for(int layer=0;layer<3;layer++)
            {
                float r=layer==0?.58f:layer==1?.50f:.31f,z=layer*.016f;
                Color(layer==0?0xac6120:layer==1?0xffc32c:0xfffadd);
                glBegin(Fan);V(0,0,z);
                for(int j=0;j<=8;j++)
                {
                    float a=j*Tau/8,k=j%2==0?r:r*.39f;
                    V(k*Cos(a)*.84f,k*Sin(a),z);
                }
                glEnd();
            }
            glPopMatrix();
            for(int j=0;j<4;j++)
            {
                float a=t+j*Tau/4;
                Orb(p.X+.59f*Cos(a),.9f+.56f*Sin(a*3),p.Z+.45f*Sin(a),.044f,.08f,.044f,0xfff6b5,6,4);
            }
        }
    }

    struct CoinDrop
    {
        internal P At;
        internal float Born;
    }

    readonly List<CoinDrop> coins=new List<CoinDrop>();
    int goldCount;

    void CollectCoins()
    {
        int before=goldCount;
        for(int i=coins.Count-1;i>=0;i--)
        {
            CoinDrop coin=coins[i];
            if(clock-coin.Born<.28f||(coin.At-player).Length>1.28f)continue;
            if(!ClearSegment(coin.At,player,.06f,0))continue;
            coins.RemoveAt(i);
            goldCount++;
            Burst(coin.At,.42f,0xffd65d,8);
        }
        if(goldCount!=before)Play(Sounds.Coin);
    }

    void DrawCoins()
    {
        foreach(CoinDrop coin in coins)
        {
            P p=coin.At;
            if(Math.Abs(p.X-camera.X)>24||Math.Abs(p.Z-camera.Z)>19)continue;
            float age=clock-coin.Born;
            float rise=age<.28f?.45f*Sin(age/.28f*Tau*.5f):.055f*Sin((age-.28f)*5);
            SoftDisc(p.X,.086f,p.Z,.30f,.23f,.35f);
            glPushMatrix();
            glTranslatef(p.X,.43f+rise,p.Z);
            glRotatef(-Yaw,0,1,0);glRotatef(-Pitch,1,0,0);
            glRotatef(56*Sin(age*3.4f+p.X),0,1,0);
            glRotatef(90,1,0,0);
            Frustum(0,-.057f,0,.235f,.235f,.109f,0xb67524,18);
            Disc(0,.056f,0,.222f,.222f,0xffc739,1,18);
            Ring(0,.060f,0,.202f,.031f,0xffed90,1,18);
            Disc(0,.064f,0,.080f,.128f,0xfff3b0,1,4);
            glPopMatrix();
        }
    }

    void VerifyCoins()
    {
        Reset();
        enemies.Clear();
        player=new P(0,0);
        var target=new Enemy(2,0,2);
        HurtEnemy(target,1);
        if(coins.Count!=0)throw new InvalidOperationException("Nonlethal drop");
        HurtEnemy(target,1);
        HurtEnemy(target,6);
        if(coins.Count!=1||(coins[0].At-target.At).Length>.001f)
            throw new InvalidOperationException("Coin location or duplicate drop");
        clock=.5f;CollectCoins();
        if(goldCount!=0)throw new InvalidOperationException("Pickup outside radius");
        player=target.At;
        CollectCoins();CollectCoins();
        if(goldCount!=1||coins.Count!=0)throw new InvalidOperationException("Coin pickup");
        Reset();
        if(goldCount!=0||coins.Count!=0)throw new InvalidOperationException("Coin reset");
    }
}
