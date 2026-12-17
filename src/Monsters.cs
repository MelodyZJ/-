using System;
using System.Collections.Generic;

internal enum MonsterKind { Slime, Sprout, Wisp, Golem, Warden }

internal sealed class Enemy
{
    internal P Home,At,Facing=new P(0,1),Target;
    internal int Hp,MaxHp;
    internal MonsterKind Kind;
    internal float Flash,ThawAt,ReadyAt,AlertUntil,AttackTime,StaggerUntil;
    internal bool Windup;
    internal Enemy(float x,float z,int hp=3,MonsterKind kind=MonsterKind.Slime)
    {At=Home=new P(x,z);Hp=MaxHp=hp;Kind=kind;}
}

internal sealed partial class Expedition
{
    sealed class EnemyShot
    {
        internal P At,Velocity;
        internal float Life=1.75f;
    }

    readonly List<EnemyShot> enemyShots=new List<EnemyShot>();
    readonly float[] detect={9.3f,10.8f,12.5f,10.3f};
    readonly float[] speed={2.75f,3.85f,2.55f,2.32f};
    readonly float[] range={1.52f,1.2f,7.1f,2.10f};
    readonly float[] windup={.29f,.19f,.49f,.66f};
    readonly float[] cadence={.86f,.67f,1.66f,1.54f};
    readonly int[] health={3,2,4,8};
    const int NavSize=(int)Town.Edge*2;
    readonly bool[] openCell=new bool[NavSize*NavSize];
    readonly int[] navDistance=new int[NavSize*NavSize];
    readonly int[] navQueue=new int[NavSize*NavSize];
    int navFocus=-1;
    const int EnemyLimit=120;
    const float InitialClearance=18f;
    const float GateClearance=14f;
    bool CanSpawn(P p)
    {
        return (p-Town.Exit).Length>=GateClearance&&OutsideView(p,3.5f)&&!town.Blocks(p,.58f);
    }
    float nextWave;
    int waveNumber;
    static readonly P[] NavDirections={new P(1,0),new P(-1,0),new P(0,1),new P(0,-1)};

    void ResetMonsters()
    {
        nextWave=15;waveNumber=0;
        enemyShots.Clear();enemies.Clear();navFocus=-1;
        SpawnPack(-23.5f,-1.15f,MonsterKind.Slime,MonsterKind.Sprout,MonsterKind.Slime);
        SpawnPack(23.8f,-1.4f,MonsterKind.Slime,MonsterKind.Wisp,MonsterKind.Sprout);
        SpawnPack(-4.8f,-21.6f,MonsterKind.Sprout,MonsterKind.Wisp,MonsterKind.Slime,MonsterKind.Sprout);
        SpawnPack(9.3f,25.4f,MonsterKind.Slime,MonsterKind.Sprout,MonsterKind.Golem);
        SpawnPack(16.8f,-10.1f,MonsterKind.Wisp,MonsterKind.Sprout,MonsterKind.Slime,MonsterKind.Golem);
        SpawnPack(-17.1f,-11.8f,MonsterKind.Wisp,MonsterKind.Slime,MonsterKind.Sprout,MonsterKind.Slime);
        SpawnPack(-12.8f,17.5f,MonsterKind.Golem,MonsterKind.Slime,MonsterKind.Sprout);
        SpawnPack(6.8f,-34.2f,MonsterKind.Golem,MonsterKind.Sprout,MonsterKind.Slime,MonsterKind.Wisp);
        SpawnPack(-32.8f,6.2f,MonsterKind.Golem,MonsterKind.Sprout,MonsterKind.Wisp,MonsterKind.Sprout);
        SpawnPack(34.0f,9.2f,MonsterKind.Wisp,MonsterKind.Slime,MonsterKind.Sprout,MonsterKind.Golem);
        SpawnPack(21.5f,32.5f,MonsterKind.Golem,MonsterKind.Sprout,MonsterKind.Wisp,MonsterKind.Slime);
        SpawnPack(-9.7f,33.1f,MonsterKind.Golem,MonsterKind.Wisp,MonsterKind.Slime,MonsterKind.Sprout);
        SpawnPack(27.5f,-22.0f,MonsterKind.Slime,MonsterKind.Sprout,MonsterKind.Wisp);
        SpawnPack(-25.8f,23.0f,MonsterKind.Golem,MonsterKind.Sprout,MonsterKind.Slime);
    }

    void SpawnPack(float x,float z,params MonsterKind[] kinds)
    {
        for(int i=0;i<kinds.Length;i++)
        {
            for(int attempt=0;attempt<100;attempt++)
            {
                float angle=i*Tau/kinds.Length+attempt*2.4f,r=1.15f+attempt*.14f;
                P pos=new P(x+Cos(angle)*r,z+Sin(angle)*r);
                if(attempt>=36)pos=Town.Start+new P(Cos(angle),Sin(angle))*(26+attempt%21);
                if(!CanSpawn(pos)||(pos-Town.Start).Length<InitialClearance)continue;
                bool crowded=false;
                foreach(var other in enemies)if((other.At-pos).Length<1.13f){crowded=true;break;}
                if(crowded)continue;
                enemies.Add(new Enemy(pos.X,pos.Z,health[(int)kinds[i]],kinds[i]));break;
            }
        }
    }

    float viewWidth=HalfView*1280/760;
    bool OutsideView(P point,float margin)
    {
        P d=point-camera;
        return Math.Abs(C*d.X+S*d.Z)>viewWidth+margin||
               Math.Abs((C*d.Z-S*d.X)*SP)>HalfView+margin;
    }

    void TickReinforcements()
    {
        if(warden!=null||gateCleared||clock<nextWave)return;
        int tier=Math.Min(6,(int)(clock/60));
        nextWave=clock+15-tier;
        waveNumber++;
        enemies.RemoveAll(enemy=>enemy.Hp<=0);
        int count=Math.Min(EnemyLimit-enemies.Count,2+tier);
        if(count<=0)return;
        RefreshNav();
        for(int i=0;i<count;i++)
        {
            for(int attempt=0;attempt<48;attempt++)
            {
                float angle=waveNumber*2.4f+i*Tau/count+attempt*2.4f;
                float radius=19f+(attempt*7+i*3+waveNumber)%14;
                P at=player+new P(Cos(angle),Sin(angle))*radius;
                if(!CanSpawn(at)||navDistance[Cell(at)]<0)continue;
                bool occupied=false;
                foreach(var other in enemies)
                    if((other.At-at).Length<1.35f){occupied=true;break;}
                if(occupied)continue;
                int kind=(waveNumber+i)%health.Length;
                var enemy=new Enemy(at.X,at.Z,health[kind],(MonsterKind)kind);
                enemy.AlertUntil=clock+19;
                enemies.Add(enemy);
                Burst(at,.35f,0xd3b1f7,8);
                break;
            }
        }
    }

    void VerifyWaves()
    {
        Reset();
        clock=14.9f;TickReinforcements();
        if(enemies.Count!=50)throw new InvalidOperationException("Early wave");
        clock=15;TickReinforcements();
        if(enemies.Count!=52)throw new InvalidOperationException("First wave");
        for(int i=50;i<enemies.Count;i++)
            if(!OutsideView(enemies[i].At,3.5f)||(enemies[i].At-player).Length<9.9f||town.Blocks(enemies[i].At,.5f))
                throw new InvalidOperationException("Invalid spawn point");
        clock=60;TickReinforcements();
        if(enemies.Count!=55||nextWave!=74)throw new InvalidOperationException("Wave scaling");
        for(int i=0;i<40;i++){clock=nextWave;TickReinforcements();}
        if(enemies.Count!=EnemyLimit)throw new InvalidOperationException("Wave population limit");
        enemies[0].Hp=0;clock=nextWave;TickReinforcements();
        if(enemies.Count!=EnemyLimit||enemies[0].Hp==0)throw new InvalidOperationException("Wave replacement");
        // Exercise waves with the gate outside the viewport but inside spawn range.
        player=camera=Town.Exit-new P(24,0);
        for(int wave=0;wave<40;wave++)
        {
            enemies.Clear();clock=nextWave;TickReinforcements();
            if(enemies.Count==0)throw new Exception("Missing reinforcements");
            foreach(var e in enemies)
                if((e.At-Town.Exit).Length<GateClearance)throw new Exception("Wave near gate");
        }
        Reset();
    }

    void VerifyMonsters()
    {
        Reset();
        if(enemies.Count!=50)throw new InvalidOperationException("Monster spawn count");
        foreach(var monster in enemies)
            if(!CanSpawn(monster.At))throw new InvalidOperationException("Invalid starting monster position");
        for(int frame=0;frame<890;frame++)
            Step(1f/60,new P(),false,false,false,false);
        foreach(var enemy in enemies)
            if((enemy.At-player).Length<InitialClearance||enemy.AlertUntil>0||enemy.Windup)
                throw new InvalidOperationException("Enemy entered the starting area before the first wave");
        if(hp!=5||enemyShots.Count>0)throw new InvalidOperationException("Unsafe start");
        for(int kind=0;kind<4;kind++)
        {
            Reset();enemies.Clear();
            player=new P(0,0);
            var target=new Enemy(0,kind==2?-4f:-.86f,health[kind],(MonsterKind)kind);
            enemies.Add(target);
            for(int i=0;i<80&&hp==5;i++)Step(.02f,new P(),false,false,false,false);
            if(hp!=4)throw new InvalidOperationException("Attack check failed for "+target.Kind);
        }
        Reset();
    }

    void InitNav()
    {
        for(int i=0;i<openCell.Length;i++)openCell[i]=!town.Blocks(CellPoint(i),.43f);
    }

    static int Cell(P p)
    {
        int x=Math.Max(0,Math.Min(NavSize-1,(int)(p.X+Town.Edge)));
        int z=Math.Max(0,Math.Min(NavSize-1,(int)(p.Z+Town.Edge)));
        return z*NavSize+x;
    }
    static P CellPoint(int index){return new P(index%NavSize-Town.Edge+.5f,index/NavSize-Town.Edge+.5f);}

    void RefreshNav()
    {
        int index=Cell(player);
        if(index==navFocus)return;
        navFocus=index;
        for(int i=0;i<navDistance.Length;i++)navDistance[i]=-1;
        int first=0,end=0;
        for(int z=-1;z<=1;z++)for(int x=-1;x<=1;x++)
        {
            int origin=Cell(player+new P(x,z));
            if(!openCell[origin]||navDistance[origin]>=0)continue;
            if((CellPoint(origin)-player).Length>1.8f||!ClearSegment(CellPoint(origin),player,.26f,0))continue;
            navDistance[origin]=0;navQueue[end++]=origin;
        }
        while(first<end)
        {
            int current=navQueue[first++];
            int column=current%NavSize;
            for(int d=0;d<4;d++)
            {
                int next=d==0?(column==NavSize-1?-1:current+1):
                    d==1?(column==0?-1:current-1):d==2?current+NavSize:current-NavSize;
                if(next<0||next>=navDistance.Length||!openCell[next]||navDistance[next]>=0)continue;
                navDistance[next]=navDistance[current]+1;
                navQueue[end++]=next;
            }
        }
    }

    bool ClearSegment(P a,P b,float radius,float height)
    {
        P delta=b-a;
        int count=Math.Max(1,(int)Math.Ceiling(delta.Length/.38f));
        for(int i=1;i<=count;i++)
            if(town.Blocks(a+delta*(i/(float)count),radius,height))return false;
        return true;
    }

    P Pursuit(Enemy e,float radius)
    {
        if(ClearSegment(e.At,player,radius,0))return player-e.At;
        RefreshNav();
        int cell=Cell(e.At),best=navDistance[cell];
        P target=CellPoint(cell);
        foreach(P direction in NavDirections)
        {
            P next=target+direction;
            int attempt=Cell(next);
            int distance=navDistance[attempt];
            if(distance<0||best>=0&&distance>=best||!ClearSegment(e.At,next,radius,0))continue;
            best=distance;target=next;
            return target-e.At;
        }
        P local=target-e.At;
        return local.Length>.1f?local:player-e.At;
    }

    void TickMonsters(float dt)
    {
        foreach(var e in enemies)
        {
            if(e.Hp<=0)continue;
            e.Flash-=dt;
            if(clock<e.ThawAt||clock<e.StaggerUntil)continue;
            if(e==warden){TickWarden(dt);if(dead)break;continue;}
            int kind=(int)e.Kind;
            P to=player-e.At;
            float distance=to.Length,radius=e.Kind==MonsterKind.Golem?.44f:.34f;
            bool sight=distance<detect[kind]+1&&ClearSegment(e.At,player,.055f,.68f);
            if(distance<detect[kind]&&sight)e.AlertUntil=clock+3.8f;
            if(e.Windup)
            {
                if(clock<e.AttackTime)continue;
                e.Windup=false;e.ReadyAt=clock+cadence[kind];
                if(e.Kind==MonsterKind.Wisp)
                {
                    enemyShots.Add(new EnemyShot{At=e.At+e.Facing*.5f,Velocity=e.Facing*7.6f});
                    Burst(e.At+e.Facing*.5f,.82f,0xef9cbc,7);
                }
                else if(e.Kind==MonsterKind.Golem)
                {
                    AddCombatFx(e.At,Spell.None,.41f,2.27f,0xebac74,.24f);
                    Burst(e.At,.28f,0xd4a783,15);
                    if(distance<2.22f&&sight)DamagePlayer(e.At);
                }
                else
                {
                    Move(ref e.At,e.Facing*(e.Kind==MonsterKind.Slime?.76f:.48f),radius);
                    if((player-e.At).Length<.97f&&ClearSegment(e.At,player,.06f,.68f))DamagePlayer(e.At);
                }
                if(dead)break;
                continue;
            }
            if(clock>=e.AlertUntil)
            {
                P home=e.Home-e.At;
                if(home.Length>.26f)Advance(e,home,dt*.94f,radius,false);
                continue;
            }
            if(distance<range[kind]&&sight&&clock>=e.ReadyAt)
            {
                e.Facing=distance>.04f?to.Unit:e.Facing;
                e.Target=e.At+e.Facing*Math.Min(range[kind],distance);
                e.Windup=true;e.AttackTime=clock+windup[kind];continue;
            }
            if(e.Kind==MonsterKind.Wisp&&sight&&distance<3.3f)
            {
                Advance(e,to*(-1),dt*speed[kind],radius,true);
                continue;
            }
            if(distance>(e.Kind==MonsterKind.Wisp&&sight?5.9f:.64f))
                Advance(e,Pursuit(e,radius),dt*speed[kind],radius,true);
        }
        if(!dead)TickEnemyShots(dt);
    }

    void Advance(Enemy e,P heading,float length,float radius,bool separate)
    {
        P movement=heading.Unit;
        if(separate)
            foreach(var other in enemies)
            {
                if(other==e||other.Hp<=0)continue;
                P apart=e.At-other.At;
                float distance=apart.Length;
                if(distance<.92f&&distance>.015f)movement+=apart.Unit*((.92f-distance)*.75f);
            }
        if(movement.Length<.01f)return;
        e.Facing=movement.Unit;
        Move(ref e.At,e.Facing*length,radius);
    }

    void TickEnemyShots(float dt)
    {
        for(int i=enemyShots.Count-1;i>=0;i--)
        {
            var shot=enemyShots[i];
            P next=shot.At+shot.Velocity*dt;
            bool blocked=town.Blocks(next,.12f,.76f)||town.Blocks((shot.At+next)*.5f,.10f,.76f);
            bool hit=!blocked&&((player-next).Length<.48f||(player-(shot.At+next)*.5f).Length<.48f);
            shot.Life-=dt;
            if(hit)DamagePlayer(shot.At);
            if(blocked||hit||shot.Life<=0){Burst(next,.70f,0xe6a1c8,6);enemyShots.RemoveAt(i);}
            else shot.At=next;
            if(dead)break;
        }
    }

    void DamagePlayer(P source)
    {
        if(invuln>0||dead)return;
        hp--;Play(Sounds.Hurt);invuln=.67f;healthFlash=.23f;
        Move(ref player,(player-source).Unit*.43f,.31f);
        Burst(player,.61f,0xf5a09c,12);
        KickCamera(.12f);
        if(hp<=0){dead=true;extraction=0;}
    }

    void DrawEnemy(Enemy e)
    {
        float x=e.At.X,z=e.At.Z;
        if(e==warden){DrawWarden();return;}
        if(OutsideView(e.At,3))return;
        bool frozen=clock<e.ThawAt;
        int kind=(int)e.Kind;
        float size=e.Kind==MonsterKind.Golem?1.43f:e.Kind==MonsterKind.Sprout?.89f:1;
        float tick=frozen?.24f:.5f+.5f*Sin(wind*(e.Kind==MonsterKind.Sprout?10:5)+x*1.3f);
        float tell=e.Windup&&!frozen?Math.Max(0,1-(e.AttackTime-clock)/windup[kind]):0;
        Shadow(x,z,.55f*size,.44f*size,.081f,1.04f*size);
        if(tell>0)DrawTell(e,tell);
        glPushMatrix();glTranslatef(x,0,z);
        glRotatef((float)(Math.Atan2(e.Facing.X,e.Facing.Z)*360/Tau),0,1,0);
        glScalef(size,size,size);
        int body=frozen?0x9dd7ed:e.Flash>0?0xffe2d1:e.Kind==MonsterKind.Golem?0x9b8a7d:
            e.Kind==MonsterKind.Wisp?0xe0a4c6:e.Kind==MonsterKind.Sprout?0x83ae73:0xad8ac6;
        float lower=.38f+tick*.11f-tell*.10f;
        if(e.Kind==MonsterKind.Golem)DrawGolem(body,tell);
        else
        {
            if(e.Kind==MonsterKind.Wisp)
            {
                lower+=.37f+tick*.15f;
                Orb(0,lower,-.02f,.38f,.42f,.35f,body,14,8);
                Frustum(0,lower-.61f,0,.036f,.24f,.33f,body,9,.05f);
                for(int i=-1;i<=1;i+=2)
                {
                    Orb(i*.39f,lower-.018f,-.03f,.16f,.10f,.21f,0xf3c3d9,8,5);
                    Orb(i*.50f,lower+.10f,-.08f,.13f,.061f,.19f,0xefd4e5,8,5);
                }
                Eyes(lower+.014f,.307f,.095f);
            }
            else if(e.Kind==MonsterKind.Sprout)
            {
                Orb(0,lower,0,.37f,.37f,.33f,body,12,7);
                for(int i=-1;i<=1;i+=2)
                {
                    Orb(i*.23f,.15f+tick*.08f,i*.10f,.18f,.12f,.17f,0xa77d5d,9,5);
                    glPushMatrix();glTranslatef(i*.20f,lower+.40f,0);glRotatef(i*38,0,0,1);
                    Orb(0,.13f,0,.12f,.29f,.076f,frozen?0xb8eaf5:0xa9d58c,9,5);glPopMatrix();
                }
                Orb(0,lower+.41f,.012f,.09f,.10f,.09f,0xf5d293,8,5);
                Eyes(lower+.018f,.298f,.109f);
            }
            else
            {
                Orb(0,lower,0,.53f-tick*.07f,.36f+tick*.11f,.47f,body,14,8);
                Orb(-.23f,lower+.32f,0,.147f,.21f,.15f,body,10,6);
                Orb(.19f,lower+.31f,0,.142f,.19f,.14f,body,10,6);
                Eyes(lower+.02f,.407f,.139f);
            }
        }
        glPopMatrix();
        if(frozen)
        {
            Ring(x,.115f,z,.66f*size,.074f,0xd5f4fc);
            for(int i=0;i<5;i++)
            {
                float a=i*Tau/5,px=x+Cos(a)*.45f*size,pz=z+Sin(a)*.45f*size;
                Frustum(px,.09f,pz,.11f,.06f,.32f*size,0xbde5fc,5);
                Frustum(px,.09f+.32f*size,pz,.06f,0,.20f*size,0xe3f6ff,5,.035f);
            }
        }
        if(e.Hp<e.MaxHp||frozen||tell>0)
        {
            glPushMatrix();glTranslatef(x,1.37f*size,z);glRotatef(-Yaw,0,1,0);glRotatef(-Pitch,1,0,0);
            float width=.67f/e.MaxHp;
            for(int i=0;i<e.MaxHp;i++)Box((i-(e.MaxHp-1)/2f)*width,0,0,width-.018f,.066f,.014f,i<e.Hp?0xf4bd9f:0x625362);
            if(frozen)Box(0,.11f,0,.63f*Math.Min(1,(e.ThawAt-clock)/3),.041f,.014f,0xc7f2fc);
            glPopMatrix();
        }
    }

    void Eyes(float y,float z,float spacing)
    {
        for(int i=-1;i<=1;i+=2)
        {
            Orb(i*spacing,y,z,.051f,.067f,.038f,0x4f4661,8,5);
            Orb(i*spacing-.013f,y+.022f,z+.030f,.018f,.019f,.009f,0xffefd0,6,4);
            Orb(i*(spacing+.086f),y-.083f,z-.036f,.065f,.037f,.025f,0xe8a4ba,8,5);
        }
        Orb(0,y-.091f,z+.026f,.049f,.027f,.016f,0x775375,8,5);
    }

    void DrawGolem(int c,float tell)
    {
        for(int i=-1;i<=1;i+=2)
        {
            Box(i*.20f,.026f,.085f,.30f,.19f,.37f,0x7d6d64);
            Orb(i*.45f,.39f+tell*.45f,.064f+tell*.07f,.19f,.23f,.192f,c,7,5);
        }
        Orb(0,.46f,0,.42f,.43f,.36f,c,8,5);
        Orb(0,.87f,.015f,.35f,.28f,.30f,c,8,5);
        Orb(-.15f,1.08f,-.092f,.19f,.074f,.14f,0x85a485,8,4);
        Eyes(.868f,.278f,.112f);
        Orb(0,.55f,.338f,.091f,.126f,.035f,tell>.35f?0xffc89b:0xb8d8a4,6,5);
    }

    void DrawTell(Enemy enemy,float t)
    {
        P center=enemy.Kind==MonsterKind.Golem?enemy.At:enemy.Target;
        float r=enemy.Kind==MonsterKind.Golem?2.22f:enemy.Kind==MonsterKind.Wisp?.26f:.83f;
        glEnable(Blend);glDepthMask(0);
        Disc(center.X,.105f,center.Z,r,r,0xd97477,.12f+.19f*t);
        Ring(center.X,.109f,center.Z,r,.065f,0xffaa9a,.75f);
        Ring(center.X,.112f,center.Z,Math.Max(.13f,r*t),.055f,0xffc4a8,.77f);
        if(enemy.Kind==MonsterKind.Wisp)
            for(int i=1;i<=10;i++)
            {
                P p=enemy.At+enemy.Facing*(i*.61f);
                if(town.Blocks(p,.04f,.67f))break;
                Disc(p.X,.116f,p.Z,.043f+t*.031f,.043f+t*.031f,0xf0a1bb,.48f);
            }
        glDepthMask(1);glDisable(Blend);
    }

    void DrawEnemyShots()
    {
        foreach(var shot in enemyShots)
        {
            for(int j=3;j>=0;j--)
            {
                P p=shot.At-shot.Velocity*(j*.018f);
                float r=.158f-j*.024f;
                Orb(p.X,.76f,p.Z,r,r,r,j==0?0xffd1dd:0xcf82b7,9,5);
            }
        }
    }
}

