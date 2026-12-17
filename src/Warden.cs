using System;

internal sealed partial class Expedition
{
    Enemy warden;
    bool gateCleared;
    float repel,arrival,swingUntil,chargeTime;
    P repelDir;
    enum Strike { Sweep, Volley, Seal }
    Strike strike;
    int sequence,spread;

    void AwakenWarden()
    {
        P gate=Town.Exit;
        repelDir=(player-gate).Length>.1f?(player-gate).Unit:new P(0,1);
        // Choose an unobstructed exit from the ring even near a lamp or bench.
        for(int i=0;i<16&&!ClearSegment(player,player+repelDir*3.6f,.31f,0);i++)
            repelDir=new P(Sin(i*Tau/16),Cos(i*Tau/16));
        repel=.30f;invuln=Math.Max(invuln,1.25f);
        dash=0;rollBuffered=false;extraction=0;
        arrival=clock;sequence=0;swingUntil=0;
        warden=new Enemy(gate.X,gate.Z,88,MonsterKind.Warden){Facing=repelDir,ReadyAt=clock+1.35f};
        enemies.Add(warden);
        Burst(gate,1.2f,Gold,42);KickCamera(.25f);Play(Sounds.Thunder);
        AddCombatFx(gate,Spell.None,.58f,3.9f,0xffbd56,.16f);
    }

    void DefeatWarden()
    {
        // Death can happen inside a storm's foreach. Retire enemies without changing the list.
        foreach(var e in enemies)
            if(e.Hp>0&&Math.Min((e.At-player).Length,Math.Min((e.At-warden.At).Length,(e.At-Town.Exit).Length))<32)
            {
                e.Hp=0;Burst(e.At,.6f,Gold,5);
            }
        enemyShots.Clear();
        Burst(warden.At,1.6f,Gold,52);
        AddCombatFx(warden.At,Spell.None,.72f,7,Gold,.18f);
        warden=null;gateCleared=true;Play(Sounds.Return);
        Say("卫将已倒下，返回星门再次启动");
    }

    const float SweepRadius=3.55f,SealRadius=2.45f;
    P Ray(Enemy e,int i)
    {
        float angle=i*.21f;
        return e.Facing*Cos(angle)+new P(-e.Facing.Z,e.Facing.X)*Sin(angle);
    }

    void TickWarden(float dt)
    {
        Enemy e=warden;
        bool fast=e.Hp*2<=e.MaxHp;
        P delta=player-e.At;
        float d=delta.Length;
        if(e.Windup)
        {
            if(clock<e.AttackTime)return;
            e.Windup=false;
            e.ReadyAt=clock+(fast?.72f:1.06f);
            swingUntil=clock+.36f;
            if(strike==Strike.Volley)
            {
                for(int i=-spread;i<=spread;i++)
                {
                    P dir=Ray(e,i);
                    enemyShots.Add(new EnemyShot{At=e.At,Velocity=dir*(fast?11:9),Life=2.25f});
                }
                Play(Sounds.Storm);
            }
            else
            {
                bool melee=strike==Strike.Sweep;
                P center=melee?e.At:e.Target;
                float r=melee?SweepRadius:SealRadius;
                AddCombatFx(center,Spell.None,.38f,r,0xff8247,.19f);
                Burst(center,.42f,0xffbd63,26);
                Play(Sounds.Thunder);KickCamera(.13f);
                if((player-center).Length<r&&(!melee||ClearSegment(e.At,player,.06f,.68f)))
                    DamagePlayer(e.At);
            }
            return;
        }
        if(clock-arrival<1.25f||clock<swingUntil)return;
        if(d>.05f)e.Facing=delta.Unit;
        bool sight=ClearSegment(e.At,player,.08f,.76f);
        if(clock>=e.ReadyAt)
        {
            strike=d<3.1f&&sight?Strike.Sweep:
                !sight||d>14||sequence%3==2?Strike.Seal:Strike.Volley;
            sequence++;
            spread=fast?3:2;
            e.Target=player;
            chargeTime=(strike==Strike.Seal?1.15f:strike==Strike.Sweep?.82f:.94f)*(fast?.82f:1);
            e.Windup=true;e.AttackTime=clock+chargeTime;
            return;
        }
        if(d>1.85f)Advance(e,Pursuit(e,.43f),dt*(fast?4.55f:3.5f),.43f,false);
    }

    void DrawWarden()
    {
        Enemy e=warden;
        P p=e.At;
        float rise=Math.Min(1,(clock-arrival)/.68f);
        float charge=e.Windup?Math.Max(0,1-(e.AttackTime-clock)/chargeTime):0;
        float swing=Math.Max(0,(swingUntil-clock)/.36f);
        int metal=e.Flash>0?0xffe7bd:clock<e.ThawAt?0x8acfe1:0x284458;
        int trim=0xe1ae55,glow=e.Hp*2<=e.MaxHp?0xff542c:0x69ffe0;
        Shadow(p.X,p.Z,1.21f,.93f,.08f,3.1f);
        if(e.Windup)
        {
            glEnable(Blend);glDepthMask(0);
            if(strike==Strike.Volley)
            {
                for(int i=-spread;i<=spread;i++)
                    for(int j=2;j<19;j++)
                    {
                        P dot=p+Ray(e,i)*(j*.68f);
                        Disc(dot.X,.13f,dot.Z,.104f,.104f,0xff532b,.85f);
                    }
            }
            else
            {
                P at=strike==Strike.Sweep?p:e.Target;
                float r=strike==Strike.Sweep?SweepRadius:SealRadius;
                Disc(at.X,.12f,at.Z,r,r,0xff392e,.19f+charge*.14f);
                Ring(at.X,.13f,at.Z,r,.085f,0xd83320,.96f);
                Ring(at.X,.14f,at.Z,r*(1-charge)+.04f,.064f,0xffdc86,.94f);
            }
            glDepthMask(1);glDisable(Blend);
        }
        glPushMatrix();glTranslatef(p.X,(rise-1)*4.7f,p.Z);
        glRotatef((float)(Math.Atan2(e.Facing.X,e.Facing.Z)*360/Tau),0,1,0);
        glRotatef(-115*swing,0,1,0);
        // A bronze clock wheel, layered cuirass and crimson horsehair crest.
        glPushMatrix();glTranslatef(0,2.84f,-.68f);glRotatef(90,1,0,0);
        Ring(0,0,0,1.64f,.13f,trim);
        for(int i=0;i<12;i++)
        {
            float a=i*Tau/12+clock*.42f;
            Orb(Cos(a)*1.62f,0,Sin(a)*1.62f,.105f,.09f,.105f,i%3==0?glow:trim,7,4);
        }
        glPopMatrix();
        for(int side=-1;side<=1;side+=2)
        {
            float stride=e.Windup?0:Sin(clock*8)*.15f*side;
            Box(.48f*side,.06f,stride,.67f,1.05f,.82f,metal);
            Box(.48f*side,.14f,.21f+stride,.72f,.27f,.95f,0x172836);
            Box(1.1f*side,1.28f,.14f,.61f,1.13f,.67f,metal);
            for(int j=0;j<3;j++)
            {
                float x=(1.32f-j*.12f)*side,y=2.04f+j*.28f;
                Box(x,y,0,.8f,.31f,1.17f,metal);
                Box(x,y,-.01f,.84f,.072f,1.22f,trim);
            }
        }
        for(int j=0;j<5;j++)
        {
            float r=j<2?1.12f-j*.14f:.73f+j*.065f;
            Frustum(0,.84f+j*.39f,0,r,r*.9f,.43f,metal,8);
            Frustum(0,.84f+j*.39f,0,r+.02f,r,.074f,trim,8);
        }
        Orb(0,2.21f,.89f,.31f,.38f,.18f,trim);
        Orb(0,2.21f,1.02f,.2f,.26f,.1f,glow);
        Frustum(0,2.76f,0,.72f,.57f,.91f,0x152737,10);
        Box(0,3.24f,.605f,.93f,.125f,.13f,glow);
        Frustum(0,3.42f,0,.94f,.5f,.43f,metal,10);
        Frustum(0,3.4f,0,.96f,.95f,.08f,trim,10);
        for(int i=0;i<6;i++)Orb(0,3.94f+.32f*Sin(i*.62f),-.21f*i,.16f,.31f,.27f,0xbe3832,8,5);
        glPushMatrix();glTranslatef(1.26f,1.55f,.74f);
        glRotatef(36-67*charge+54*swing,1,0,0);
        Box(0,-.52f,0,.18f,1.05f,.18f,0x813427);
        Box(0,.34f,0,1.15f,.17f,.33f,trim);
        Box(0,.51f,0,.58f,2.53f,.17f,0xaac3ce);
        Box(0,.51f,.095f,.12f,2.52f,.045f,glow);
        Frustum(0,3.04f,0,.35f,0,.63f,0xe2e9ec,4);
        glPopMatrix();glPopMatrix();
    }

    void VerifyWarden()
    {
        if(warden==null||extraction>0)throw new Exception("Gate lock");
        VerifyWavesStopped();
        for(int i=0;i<10;i++)Step(.04f,new P(),false,false,false,false);
        if((player-Town.Exit).Length<2)throw new Exception("Gate repel");
        player=Town.Exit;
        Step(.02f,new P(),false,false,false,true);
        if(extraction>0)throw new Exception("Premature escape");
        clock+=2;invuln=0;TickMonsters(.02f);
        if(!warden.Windup||strike!=Strike.Sweep)throw new Exception("Sweep warning");
        clock+=1;TickMonsters(.02f);
        if(hp!=2)throw new Exception("Sweep damage");
        player=Town.Exit+new P(0,6);
        clock+=2;TickMonsters(.02f);clock+=1.3f;TickMonsters(.02f);
        if(enemyShots.Count==0)throw new Exception("Volley");
        HurtEnemy(warden,44);
        clock+=2;TickMonsters(.02f);
        if(strike!=Strike.Seal||spread!=3||chargeTime>=1)throw new Exception("Overload seal");
        invuln=0;hp=5;
        clock+=1;TickMonsters(.02f);
        if(hp!=4)throw new Exception("Seal damage");
        var nearby=new Enemy(player.X+2,player.Z);enemies.Add(nearby);
        HurtEnemy(warden,100);
        if(!gateCleared||nearby.Hp!=0||enemyShots.Count!=0)throw new Exception("Gate clear");
        VerifyWavesStopped();
        player=Town.Exit;
        Step(.016f,new P(),false,false,false,true);
    }
}
