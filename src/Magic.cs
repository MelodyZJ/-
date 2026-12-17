using System;
using System.Collections.Generic;

internal sealed partial class Expedition
{
    enum Spell { None, Bolt, Fireball, Freeze, Storm }

    static readonly string[] SpellNames={"火球","冻结","闪电风暴"};
    static readonly string[] PadSkillKeys={"LB","LT","X"};
    static readonly int[] SpellCosts={26,24,36};
    static readonly int[] SpellColors={0xf4ad78,0xabe7ff,0xe1c2ff};
    static readonly float[] SpellCooldowns={2.6f,5.8f,5.4f};
    const float SpellRange=9.0f, StormRadius=3.10f, FreezeRadius=2.75f;

    sealed class Fireball
    {
        internal P Start, End;
        internal Enemy Tracked;
        internal float Age, Travel;
        internal P Position(float t){return Start+(End-Start)*t;}
        internal float Height(float t){return 1.03f*(1-t)+.19f*t+11.4f*t*(1-t);}
    }
    sealed class Field
    {
        internal P Center;
        internal Spell Kind;
        internal float Age;
        internal int Pulses;
        internal float Duration {get{return Kind==Spell.Storm?1.20f:3f;}}
        internal float Radius {get{return Kind==Spell.Storm?StormRadius:FreezeRadius;}}
    }

    readonly float[] readyAt=new float[3];
    readonly List<Fireball> fireballs=new List<Fireball>();
    readonly List<Field> fields=new List<Field>();
    Spell casting, queuedSkill;
    Enemy lockedTarget;
    P castAim, castTarget, queuedTarget;
    float castAge, manaQuiet, queueUntil;
    bool released, lastLeftTrigger;

    void ResetMagic()
    {
        Array.Clear(readyAt,0,readyAt.Length);
        fireballs.Clear();fields.Clear();
        casting=queuedSkill=Spell.None;castAim=aim;castAge=manaQuiet=queueUntil=0;released=false;
    }

    float Windup {get{return casting==Spell.Bolt?.085f:.155f;}}
    float PoseDuration {get{return casting==Spell.Bolt?.28f:.44f;}}

    bool BeginCast(Spell spell,P target)
    {
        if(casting!=Spell.None||dash>0)return false;
        if(spell!=Spell.Bolt)
        {
            int slot=(int)spell-2;
            if(clock<readyAt[slot])return false;
            if(mana<SpellCosts[slot]){Say("魔力不足");return false;}
            mana-=SpellCosts[slot];
            manaQuiet=.72f;
            readyAt[slot]=clock+SpellCooldowns[slot];
            target=ClampTarget(target);
            if(spell==Spell.Fireball)target=GuideFireball(target);
        }
        P direction=(target-player).Unit;
        castAim=direction.Length>.01f?direction:aim;
        castTarget=target;
        casting=spell;castAge=0;released=false;
        return true;
    }

    P ClampTarget(P target)
    {
        P delta=target-player;
        target=player+delta.Unit*Math.Min(SpellRange,delta.Length);
        const float limit=Town.Edge-.35f;
        return new P(Math.Max(-limit,Math.Min(limit,target.X)),Math.Max(-limit,Math.Min(limit,target.Z)));
    }

    P GuideFireball(P target)
    {
        P direction=(target-player).Unit;
        float best=usingPad?1.5f:1.13f;
        P result=target;
        lockedTarget=null;
        foreach(var slime in enemies)
        {
            P delta=slime.At-player;
            if(slime.Hp<=0||delta.Length>SpellRange)continue;
            float error=(slime.At-target).Length;
            if(usingPad&&direction.Length>0)
            {
                float forward=delta.X*direction.X+delta.Z*direction.Z;
                if(forward>1)error=Math.Min(error,(delta-direction*forward).Length+.065f*forward);
            }
            if(error<best){best=error;result=slime.At;lockedTarget=slime;}
        }
        return result;
    }

    void TickCasting(float dt,bool basic,Spell skill,P target)
    {
        manaQuiet=Math.Max(0,manaQuiet-dt);
        if(manaQuiet==0)mana=Math.Min(100,mana+18*dt);
        if(casting!=Spell.None)
        {
            castAge+=dt;
            if(!released&&castAge>=Windup){released=true;ReleaseCast();}
            if(castAge>=PoseDuration)casting=Spell.None;
        }
        if(skill!=Spell.None)
        {
            queuedSkill=skill;queuedTarget=target;queueUntil=clock+.38f;
        }
        if(clock>queueUntil)queuedSkill=Spell.None;
        if(queuedSkill!=Spell.None&&casting==Spell.None&&dash<=0)
        {
            Spell pending=queuedSkill;queuedSkill=Spell.None;
            if(BeginCast(pending,queuedTarget))return;
        }
        if(basic)BeginCast(Spell.Bolt,player+aim);
    }

    void ReleaseCast()
    {
        P muzzle=player+castAim*.69f;
        switch(casting)
        {
            case Spell.Bolt:
                if(!town.Blocks(muzzle,.07f,.88f))bolts.Add(new Bolt{At=muzzle,Velocity=castAim*14});
                Burst(muzzle,.88f,Gold,5);
                break;
            case Spell.Fireball:
                fireballs.Add(new Fireball{Start=muzzle,End=castTarget,Tracked=lockedTarget,Travel=.48f+(castTarget-muzzle).Length*.037f});
                Burst(muzzle,1.04f,0xff9e58,11);Play(Sounds.Fireball);
                break;
            case Spell.Storm:
                fields.Add(new Field{Center=castTarget,Kind=Spell.Storm});
                Play(Sounds.Storm);
                break;
            case Spell.Freeze:
                fields.Add(new Field{Center=castTarget,Kind=Spell.Freeze});
                foreach(var slime in enemies)
                    if(slime.Hp>0&&(slime.At-castTarget).Length<=FreezeRadius)
                        {slime.ThawAt=clock+(slime==warden?.85f:3f);slime.Windup=false;}
                Burst(castTarget,.25f,0xb3e6fc,23);AddCombatFx(castTarget,Spell.Freeze,.49f,FreezeRadius,0xa1ebff,.087f);Play(Sounds.Freeze);
                break;
        }
    }

    void HurtEnemy(Enemy slime,int damage)
    {
        if(slime.Hp<=0)return;
        slime.Hp=Math.Max(0,slime.Hp-damage);
        slime.Flash=.13f;slime.AlertUntil=clock+4;
        if(slime.Hp==0)
        {
            if(slime==warden)DefeatWarden();
            coins.Add(new CoinDrop{At=slime.At,Born=clock});
            Burst(slime.At,.46f,0xccaddd,18);
        }
    }

    void TickSpells(float dt)
    {
        for(int i=fireballs.Count-1;i>=0;i--)
        {
            Fireball f=fireballs[i];f.Age+=dt;
            if(f.Tracked!=null&&f.Tracked.Hp>0&&f.Age<f.Travel*.88f)
            {
                P offset=f.Tracked.At-f.End;
                f.End+=offset.Unit*Math.Min(offset.Length,dt*5.4f);
            }
            if(f.Age<f.Travel)continue;
            Enemy victim=null;
            float closest=1.08f;
            foreach(var slime in enemies)
            {
                float dist=(slime.At-f.End).Length;
                if(slime.Hp>0&&dist<closest){closest=dist;victim=slime;}
            }
            if(victim!=null)
            {
                HurtEnemy(victim,6);if(victim!=warden)victim.Windup=false;victim.StaggerUntil=clock+.32f;
                if(victim!=warden&&victim.Hp>0&&clock>=victim.ThawAt)Move(ref victim.At,(f.End-f.Start).Unit*.58f,.44f);
            }
            Burst(f.End,.28f,0xffa858,29);
            Burst(f.End,.51f,0xffe2a1,14);
            AddCombatFx(f.End,Spell.Fireball,.36f,1.68f,0xffac57,.17f);
            Play(victim==null?Sounds.Impact:Sounds.FireHit);
            fireballs.RemoveAt(i);
        }
        for(int i=fields.Count-1;i>=0;i--)
        {
            Field field=fields[i];field.Age+=dt;
            if(field.Kind==Spell.Storm)
            {
                while(field.Pulses<3&&field.Age>=.13f+field.Pulses*.32f)
                {
                    bool hit=false;
                    foreach(var slime in enemies)
                        if(slime.Hp>0&&(slime.At-field.Center).Length<=StormRadius)
                        {
                            hit=true;
                            HurtEnemy(slime,1);
                            if(slime!=warden)slime.StaggerUntil=clock+.12f;
                            Burst(slime.At,.65f,0xdfc5ff,6);
                        }
                    Burst(field.Center,.38f,0xd3baff,11);
                    field.Pulses++;
                    AddCombatFx(field.Center,Spell.Storm,.24f,StormRadius,0xe7cfff,.10f);
                    Play(hit?Sounds.StormHit:Sounds.Thunder);
                }
            }
            if(field.Age>=field.Duration)fields.RemoveAt(i);
        }
    }

    float CastPose()
    {
        if(casting==Spell.None)return 0;
        if(castAge<Windup)return -.64f*Sin(castAge/Windup*Tau/4);
        float snap=Math.Min(1,(castAge-Windup)/.048f);
        float recovery=Math.Max(0,(castAge-Windup-.048f)/(PoseDuration-Windup-.048f));
        return (-.64f+1.64f*snap)*(1-recovery)*(1-recovery);
    }

    void VerifySpells()
    {
        Reset();enemies.Clear();player=Town.Start;
        P target=player+new P(3,2);
        var hit=new Enemy(target.X,target.Z,8);
        var adjacent=new Enemy(target.X+.78f,target.Z,8);
        enemies.Add(hit);enemies.Add(adjacent);
        if(!BeginCast(Spell.Fireball,target)||mana!=100-SpellCosts[0]||fireballs.Count!=0)
            throw new InvalidOperationException("Fireball mana or windup check failed");
        TickCasting(.17f,false,Spell.None,target);
        if(fireballs.Count!=1||fireballs[0].Height(.50f)<=3||fireballs[0].Height(1)>=.3f)
            throw new InvalidOperationException("Fireball arc check failed");
        TickSpells(.85f);
        if(hit.Hp!=2||adjacent.Hp!=8||fireballs.Count!=0)
            throw new InvalidOperationException("Single-target fireball damage check failed");
        TickCasting(.40f,false,Spell.None,target);
        if(BeginCast(Spell.Fireball,target))throw new InvalidOperationException("Skill cooldown check failed");

        Reset();enemies.Clear();
        enemies.Add(new Enemy(target.X,target.Z,6));
        enemies.Add(new Enemy(target.X+StormRadius-.2f,target.Z,6));
        enemies.Add(new Enemy(target.X+StormRadius+.2f,target.Z,6));
        if(!BeginCast(Spell.Storm,target)||mana!=64)
            throw new InvalidOperationException("Storm mana check failed");
        TickCasting(.17f,false,Spell.None,target);
        for(int i=0;i<30;i++)TickSpells(.04f);
        if(enemies[0].Hp!=3||enemies[1].Hp!=3||enemies[2].Hp!=6)
            throw new InvalidOperationException("Storm area and pulses check failed");

        Reset();enemies.Clear();
        BeginCast(Spell.Bolt,player+aim);
        Step(.03f,new P(),false,false,true,false,Spell.Freeze,target);
        for(int i=0;i<10;i++)Step(.03f,new P(),false,false,true,false);
        if(casting!=Spell.Freeze||mana!=76)
            throw new InvalidOperationException("Skill was lost while holding basic attack");

        Reset();enemies.Clear();mana=0;
        if(BeginCast(Spell.Freeze,target))throw new InvalidOperationException("Insufficient mana check failed");
        mana=100;target=player;
        enemies.Add(new Enemy(target.X+.49f,target.Z));
        enemies.Add(new Enemy(target.X+FreezeRadius+.12f,target.Z));
        if(!BeginCast(Spell.Freeze,target)||mana!=76)
            throw new InvalidOperationException("Freeze mana check failed");
        Step(.17f,new P(),false,false,false,false);
        Enemy frozen=enemies[0];
        float thawAt=frozen.ThawAt;
        P location=frozen.At;
        if(Math.Abs(thawAt-clock-3)>.0001f||enemies[1].ThawAt>0||hp!=5)
            throw new InvalidOperationException("Freeze area or duration check failed");
        enemies.RemoveAt(1);
        for(int i=0;i<149;i++)Step(.02f,new P(),false,false,false,false);
        if(hp!=5||(frozen.At-location).Length>.001f||clock>=thawAt)
            throw new InvalidOperationException("Frozen enemy moved or attacked early");
        Step(.04f,new P(),false,false,false,false);
        if(clock<=thawAt||!frozen.Windup)throw new InvalidOperationException("Frozen enemy did not thaw");
    }

    void PrepareCombatPreview()
    {
        Reset();player=camera=new P(36.0f,11.25f);aim=new P(.51f,.86f).Unit;
        enemies.Clear();
        enemies.Add(new Enemy(33.3f,10.25f,8,MonsterKind.Golem){ThawAt=3});
        enemies.Add(new Enemy(34.45f,9.55f,2,MonsterKind.Sprout){ThawAt=3});
        enemies.Add(new Enemy(38.8f,8.1f,4,MonsterKind.Wisp){Hp=4,Flash=.12f});
        enemies.Add(new Enemy(36.8f,7.65f){Hp=2});
        fields.Add(new Field{Center=new P(33.8f,10.1f),Kind=Spell.Freeze,Age=.59f});
        fields.Add(new Field{Center=new P(38.0f,8.38f),Kind=Spell.Storm,Age=.49f,Pulses=2});
        fireballs.Add(new Fireball{Start=player+aim*.69f,End=new P(39.7f,16.7f),Age=.28f,Travel=.76f});
        casting=Spell.Fireball;castAge=.218f;released=true;castAim=aim;
        readyAt[0]=1.42f;readyAt[1]=4.24f;readyAt[2]=1.61f;mana=32;
        wind=1.73f;
    }

    void DrawSpells()
    {
        if(casting>Spell.Bolt&&!released)
        {
            float r=casting==Spell.Storm?StormRadius:casting==Spell.Freeze?FreezeRadius:.48f;
            int c=SpellColors[(int)casting-2];
            glEnable(Blend);glDepthMask(0);
            Disc(castTarget.X,.107f,castTarget.Z,r,r,c,.18f);
            Ring(castTarget.X,.109f,castTarget.Z,r,.07f,c,.86f);
            glDepthMask(1);glDisable(Blend);
        }
        foreach(var f in fireballs)
        {
            Disc(f.End.X,.104f,f.End.Z,.46f,.46f,0x4d4046,.95f);
            Ring(f.End.X,.109f,f.End.Z,.48f,.087f,0xffb269,.95f);
            for(int i=9;i>=0;i--)
            {
                float t=f.Age/f.Travel-i*.037f;
                if(t<0)continue;
                P p=f.Position(t);
                float r=.29f-i*.024f;
                Orb(p.X,f.Height(t),p.Z,r,r,r,i==0?0xffe699:i<4?0xffa05f:0xe8725d,10,6);
            }
        }
        foreach(var f in fields)
        {
            bool ice=f.Kind==Spell.Freeze;
            float opacity=Math.Min(1,(f.Duration-f.Age)*4);
            glEnable(Blend);glDepthMask(0);
            Disc(f.Center.X,.11f,f.Center.Z,f.Radius,f.Radius,ice?0x8ee1f5:0xa990e3,.24f*opacity,48);
            Ring(f.Center.X,.115f,f.Center.Z,f.Radius,.10f,ice?0xcdedfa:0xe2c6ff,.91f*opacity,50);
            Ring(f.Center.X,.116f,f.Center.Z,f.Radius*.69f,.045f,ice?0xa8eafa:0xcdb2ff,.73f*opacity,50);
            glDepthMask(1);glDisable(Blend);
            if(ice)
            {
                for(int i=0;i<11;i++)
                {
                    float a=i*Tau/11f,r=f.Radius*(i%3==0?.75f:.92f);
                    float x=f.Center.X+Cos(a)*r,z=f.Center.Z+Sin(a)*r;
                    Frustum(x,.10f,z,.118f,.081f,.33f*opacity,0xbde4fa,5);
                    Frustum(x,.10f+.33f*opacity,z,.081f,0,.19f*opacity,0xe0f4fb,5,.026f);
                }
            }
            else
            {
                float since=f.Age-(.13f+Math.Max(0,f.Pulses-1)*.32f);
                if(f.Pulses>0&&since<.17f)
                {
                    for(int i=0;i<5;i++)
                    {
                        float a=i*Tau/5+f.Pulses*.8f,r=i==0?0:f.Radius*.68f;
                        Lightning(f.Center+new P(Cos(a)*r,Sin(a)*r),i,f.Pulses);
                    }
                }
            }
        }
    }

    void Lightning(P at,int seed,int pulse)
    {
        P[] points=new P[7];
        points[0]=at;
        for(int i=1;i<points.Length;i++)
            points[i]=at+new P(Sin(i*4.36f+seed+pulse)*.39f,Cos(i*2.76f+seed)*.29f);
        glEnable(Blend);glDepthMask(0);
        for(int layer=0;layer<2;layer++)
        {
            float w=layer==0?.17f:.052f;
            Color(layer==0?0xb087fb:0xfff3ec,1,layer==0?.45f:1);
            glBegin(Quads);
            for(int i=1;i<points.Length;i++)
            {
                P a=points[i-1],b=points[i];float y=.13f+(i-1)*.68f;
                Quad(a.X-w,y,a.Z,a.X+w,y,a.Z,b.X+w,y+.68f,b.Z,b.X-w,y+.68f,b.Z);
                Quad(a.X,y,a.Z-w,a.X,y,a.Z+w,b.X,y+.68f,b.Z+w,b.X,y+.68f,b.Z-w);
            }
            glEnd();
        }
        glDepthMask(1);glDisable(Blend);
    }
}

