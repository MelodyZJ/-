using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("穿越小法师")]
[assembly: System.Reflection.AssemblyProduct("穿越小法师")]

internal static class Program
{
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [STAThread] static void Main(string[] args)
    {
        bool verify=args.Length>=2&&args[0]=="--verify";
        try
        {
            SetProcessDPIAware();
            if(verify)Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using(var window=new GameWindow(verify?args[1]:null)) Application.Run(window);
        }
        catch(Exception ex)
        {
            if(verify)File.WriteAllText(args[1]+".log",ex.ToString());
            else MessageBox.Show(ex.Message,"穿越小法师",MessageBoxButtons.OK,MessageBoxIcon.Error);
            Environment.ExitCode=1;
        }
    }
}
internal sealed class GameWindow : Form
{
    readonly Expedition game;
    [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint period);
    [DllImport("winmm.dll")] static extern uint timeEndPeriod(uint period);
    readonly Stopwatch pacer=Stopwatch.StartNew();
    double deadline;
    readonly string testPath;
    bool firstFrame=true;
    readonly HashSet<Keys> keys=new HashSet<Keys>();
    readonly HashSet<Keys> pressed=new HashSet<Keys>();
    bool mouseHeld, full, quit;
    static readonly Size GameResolution=new Size(1280,760);
    Rectangle restore;
    FormBorderStyle restoreStyle;
    FormWindowState previousState;
    internal GameWindow(string preview)
    {
        testPath=preview;
        Text="穿越小法师";
        AutoScaleMode=AutoScaleMode.None;
        ClientSize=GameResolution;
        MinimumSize=new Size(820,550);
        StartPosition=FormStartPosition.CenterScreen;
        KeyPreview=true; Cursor=Cursors.Default;
        SetStyle(ControlStyles.Opaque|ControlStyles.AllPaintingInWmPaint,true);
        try { Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch(ArgumentException){}
        game=new Expedition(keys,pressed,preview);
        Shown+=delegate
        {
            if(preview!=null)
            {
                Rectangle initial=Bounds;
                FormBorderStyle initialStyle=FormBorderStyle;
                Rectangle area=full?Screen.FromControl(this).Bounds:Screen.FromControl(this).WorkingArea;
                if(WindowState!=FormWindowState.Normal||ClientSize!=GameResolution||
                    Math.Abs(initial.Left+initial.Right-area.Left-area.Right)>1||
                    Math.Abs(initial.Top+initial.Bottom-area.Top-area.Bottom)>1)
                    throw new InvalidOperationException("Startup bounds "+initial+" client "+ClientSize+" work area "+area);
                Fullscreen();
                Fullscreen();
                if(WindowState!=FormWindowState.Normal||Bounds!=initial||ClientSize!=GameResolution||FormBorderStyle!=initialStyle)
                    throw new InvalidOperationException("Fullscreen restoration");
            }
            game.Initialize(Handle,ClientSize);
            timeBeginPeriod(1);
            deadline=pacer.Elapsed.TotalSeconds;
            Application.Idle+=OnIdle;
        };
        MouseLeave+=delegate{HidePointer(false);};
        FormClosed+=delegate{HidePointer(false);Application.Idle-=OnIdle;timeEndPeriod(1);game.Shutdown(Handle);};
        Deactivate+=delegate{HidePointer(false);keys.Clear();pressed.Clear();mouseHeld=false;Capture=false;};
        KeyDown+=(sender,e)=>{if(keys.Add(e.KeyCode))pressed.Add(e.KeyCode);e.SuppressKeyPress=true;};
        KeyUp+=(sender,e)=>keys.Remove(e.KeyCode);
        MouseDown+=(sender,e)=>{if(e.Button==MouseButtons.Left){mouseHeld=true;Capture=true;}};
        MouseUp+=(sender,e)=>{if(e.Button==MouseButtons.Left){mouseHeld=false;Capture=false;}};
        MouseCaptureChanged+=delegate{if(!Capture)mouseHeld=false;};
    }
    [StructLayout(LayoutKind.Sequential)]
    struct MessageInfo
    {
        public IntPtr window;
        public uint id;
        public UIntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public Point point;
        public uint reserved;
    }
    [DllImport("user32.dll")] static extern bool PeekMessage(out MessageInfo msg,IntPtr hwnd,uint first,uint last,uint remove);
    bool cursorHidden;
    void HidePointer(bool hide)
    {
        if(hide==cursorHidden)return;
        if(hide)Cursor.Hide();else Cursor.Show();
        cursorHidden=hide;
    }
    void OnIdle(object sender,EventArgs args)
    {
        MessageInfo message;
        try
        {
            while(!IsDisposed&&!PeekMessage(out message,IntPtr.Zero,0,0,0))
            {
                if(WindowState==FormWindowState.Minimized){System.Threading.Thread.Sleep(25);continue;}
                double now=pacer.Elapsed.TotalSeconds;
                if(now<deadline)
                {
                    if(deadline-now>.0014)System.Threading.Thread.Sleep(1);
                    else System.Threading.Thread.SpinWait(120);
                    continue;
                }
                double interval=1.0/game.FrameLimit;
                if(now-deadline>interval)deadline=now;
                deadline+=interval;
                if(firstFrame)
                {
                    firstFrame=false;
                    if(testPath!=null)
                    {
                        Rectangle work=full?Screen.FromControl(this).Bounds:Screen.FromControl(this).WorkingArea;
                        if(ClientSize!=GameResolution||Math.Abs(Bounds.Left+Bounds.Right-work.Left-work.Right)>1||
                            Math.Abs(Bounds.Top+Bounds.Bottom-work.Top-work.Bottom)>1)
                            throw new InvalidOperationException("First frame bounds "+Bounds+" client "+ClientSize+" work area "+work);
                    }
                }
                if(pressed.Contains(Keys.F11))Fullscreen();
                Point mouse=PointToClient(MousePosition);
                bool active=Focused||ContainsFocus;
                quit=game.Frame(ClientSize,mouse,mouseHeld,active);
                HidePointer(active&&ClientRectangle.Contains(mouse)&&game.HideCursor);
                pressed.Clear();
                if(quit){Close();return;}
            }
        }
        catch(Exception ex)
        {
            Application.Idle-=OnIdle;
            if(testPath!=null)File.WriteAllText(testPath+".log",ex.ToString());
            else MessageBox.Show(ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Error);
            Environment.ExitCode=1;Close();
        }
    }
    protected override void OnPaint(PaintEventArgs e){}
    protected override void OnPaintBackground(PaintEventArgs e){}
    protected override bool IsInputKey(Keys data){return true;}
    void Fullscreen()
    {
        if(!full)
        {
            Rectangle screen=Screen.FromControl(this).Bounds;
            previousState=WindowState;
            restoreStyle=FormBorderStyle;
            restore=previousState==FormWindowState.Maximized?RestoreBounds:Bounds;
            WindowState=FormWindowState.Normal;
            FormBorderStyle=FormBorderStyle.None;
            Bounds=screen;
        }
        else
        {
            FormBorderStyle=restoreStyle;
            Bounds=restore;
            WindowState=previousState;
        }
        full=!full;
    }
}
internal static class Pad
{
    [StructLayout(LayoutKind.Sequential)] internal struct State
    {
        internal uint Packet;
        internal ushort Buttons;
        internal byte LT,RT;
        internal short LX,LY,RX,RY;
    }
    [DllImport("xinput1_4.dll",EntryPoint="XInputGetState")] static extern uint Modern(uint index,out State state);
    [DllImport("xinput9_1_0.dll",EntryPoint="XInputGetState")] static extern uint Legacy(uint index,out State state);
    static bool legacy,missing;
    internal static bool Read(out State pad)
    {
        pad=new State();
        if(missing)return false;
        try
        {
            for(uint i=0;i<4;i++)if((legacy?Legacy(i,out pad):Modern(i,out pad))==0)return true;
        }
        catch(DllNotFoundException)
        {
            if(legacy){missing=true;return false;}
            legacy=true;return Read(out pad);
        }
        return false;
    }
    internal static P Stick(short x,short y)
    {
        P p=new P(x/32767f,-y/32767f);
        float len=p.Length;
        return len<.22f?new P():p.Unit*Math.Min(1,(len-.22f)/.78f);
    }
}
internal sealed class Bolt
{
    internal P At,Velocity;
    internal float Life=.82f;
}
internal sealed class Spark
{
    internal P At,Velocity;
    internal float Life,Height,Up,Max;
    internal int Color;
}
internal sealed partial class Expedition : G
{
    const float Yaw=18, Pitch=50, HalfView=11.6f;
    static readonly float C=Cos(Yaw*Tau/360),S=Sin(Yaw*Tau/360),
        CP=Cos(Pitch*Tau/360),SP=Sin(Pitch*Tau/360);
    const int Ink=0x263e46, Muted=0x51676b, Cream=0xffefd0, Gold=0xfcdf92, Mint=0xaad8b6, Purple=0xc8a6e5;
    readonly HashSet<Keys> keys,pressed;
    readonly string preview;
    readonly Stopwatch watch=new Stopwatch();
    readonly List<Enemy> enemies=new List<Enemy>();
    readonly List<Bolt> bolts=new List<Bolt>();
    readonly List<Spark> sparks=new List<Spark>();
    readonly Random random=new Random(124);
    readonly Hud hud=new Hud();
    Sounds sounds;
    BackgroundMusic music;
    Town town;
    P player, camera, aim, dashDirection;
    P bufferedDirection;
    bool rollBuffered;
    int hp, shards;
    const float RollDuration=.36f,RollDistance=2.4f,RollCooldown=.83f;
    float vaultHeight,vaultTravel;
    P vaultStart;
    float mana, dash, dashCooldown, invuln, clock, gait, wind, extraction, elapsed, healthFlash;
    float last, nextHud;
    double nextPadProbe;
    string notice;
    float noticeUntil;
    bool pause, won, dead, usingPad, padConnected, moving, sprinting;
    ushort lastButtons;
    uint map, ui;
    bool uploaded;
    Bitmap overlay;
    internal Expedition(HashSet<Keys> held,HashSet<Keys> taps,string previewPath)
    {keys=held;pressed=taps;preview=previewPath;}
    void Reset()
    {
        StopGathering();
        player=camera=Town.Start;aim=new P(0,1);dashDirection=aim;
        rollBuffered=false;departing=false;flight=0;uploaded=false;
        warden=null;gateCleared=false;repel=0;hp=5;shards=0;mana=100;ResetMagic();
        vaultHeight=dash=dashCooldown=invuln=clock=gait=wind=extraction=elapsed=healthFlash=0;
        pause=won=dead=false;
        moving=sprinting=false;
        notice="";noticeUntil=0;
        foreach(var cache in town.Caches)cache.Open=false;
        bolts.Clear();sparks.Clear();enemies.Clear();
        coins.Clear();goldCount=0;
        ResetMonsters();
        ScatterStars();
        impacts.Clear();shake=0;
    }
    internal int FrameLimit {get;private set;}
    double probeMs;
    int sampleFrames;
    double sampleStart;
    Size sampledSize;

    static int SelectLimit(string renderer,double milliseconds)
    {
        return renderer=="GDI Generic"||milliseconds>1000.0/120?60:120;
    }

    // Measure the actual OpenGL device, driver and CPU together, including HUD uploads.
    double MeasureFrameTime(Size size)
    {
        Point mouse=new Point(size.Width/2,size.Height/2);
        for(int i=0;i<4;i++)Draw(size,mouse,i==0);
        glFinish();
        var timer=Stopwatch.StartNew();
        int frames=0;
        do
        {
            Draw(size,mouse,frames%6==0);
            frames++;
            if(frames%18==0)glFinish();
        }while(frames<54&&timer.ElapsedMilliseconds<400);
        glFinish();
        return timer.Elapsed.TotalMilliseconds/frames;
    }

    void MeasurePerformance(Size size)
    {
        NativeResolution=false;
        probeMs=MeasureFrameTime(size);
        FrameLimit=SelectLimit(Renderer,probeMs);
        if(FrameLimit==60&&sceneSize!=size)
        {
            NativeResolution=true;
            double nativeMs=MeasureFrameTime(size);
            FrameLimit=SelectLimit(Renderer,nativeMs);
            if(FrameLimit==120||probeMs>1000.0/60)probeMs=nativeMs;
            else NativeResolution=false;
        }
        sampledSize=size;
        sampleFrames=0;
    }

    void MonitorPerformance(double now,bool active)
    {
        if(!active||pause||dead||won||(FrameLimit==60&&sceneSize==sampledSize)){sampleFrames=0;return;}
        if(sampleFrames==0)sampleStart=now;
        sampleFrames++;
        if(now-sampleStart<3)return;
        if((sampleFrames-1)/(now-sampleStart)<FrameLimit*.90)
        {
            if(sceneSize!=sampledSize)NativeResolution=true;
            else FrameLimit=60;
        }
        sampleFrames=0;
    }

    internal void Initialize(IntPtr window,Size size)
    {
        if(size.Height>0)viewWidth=HalfView*size.Width/size.Height;
        G.Open(window);
        town=new Town();map=town.Build();cacheOrbs=true;InitNav();Reset();
        music=new BackgroundMusic(preview==null?340:0);
        sounds=new Sounds();
        if(music.Error!=null)Say("音乐无法播放");
        glGenTextures(1,out ui);glBindTexture(Texture,ui);
        glTexParameteri(Texture,0x2801,0x2601);glTexParameteri(Texture,0x2800,0x2601);
        glTexParameteri(Texture,0x2802,0x812F);glTexParameteri(Texture,0x2803,0x812F);
        MeasurePerformance(size);
        watch.Start();
    }
    internal void Shutdown(IntPtr window)
    {
        if(overlay!=null)overlay.Dispose();
        hud.Dispose();
        if(music!=null)music.Dispose();
        if(sounds!=null)sounds.Dispose();
        G.Close(window);
    }
    static P FromScreen(P delta){return new P(C*delta.X-S*delta.Z,S*delta.X+C*delta.Z);}
    bool Tap(Keys key){return pressed.Contains(key);}
    float Key(Keys plus,Keys minus){return (keys.Contains(plus)?1:0)-(keys.Contains(minus)?1:0);}
    internal bool HideCursor {get{return !pause&&!dead&&!won;}}
    bool Aiming {get{return HideCursor&&!departing;}}
    Size sceneSize;
    Point lastMouse;
    internal bool Frame(Size size,Point mouse,bool mouseHeld,bool active)
    {
        if(size.Width<1||size.Height<1)return false;
        viewWidth=HalfView*size.Width/size.Height;
        if(size!=sampledSize)
        {
            sampledSize=size;
            sampleFrames=0;
        }
        float time=(float)watch.Elapsed.TotalSeconds, dt=Math.Min(.046f,Math.Max(.001f,time-last));last=time;
        if(preview!=null)
        {
            if(benchFrames>0)return Benchmark(size,mouse);
            Verify();
            mouse=new Point(size.Width/2+188,size.Height/2-94);
            aim=(MouseWorld(size,mouse,.85f)-player).Unit;
            Draw(size,mouse,true);
            Screenshot(size.Width,size.Height,preview);
            camera=player=new P(-5.6f,7.15f);
            for(int frame=0;frame<3;frame++)
            {
                wind=.42f+frame*.61f;
                Draw(size,mouse,true);
                Screenshot(size.Width,size.Height,Path.Combine(Path.GetDirectoryName(preview)??"",
                    Path.GetFileNameWithoutExtension(preview)+"-plaza-"+frame+".png"));
            }
            wind=1.1f;
            camera=player=new P(0,-35);
            Draw(size,mouse,true);
            Screenshot(size.Width,size.Height,Path.Combine(Path.GetDirectoryName(preview)??"",Path.GetFileNameWithoutExtension(preview)+"-orchard.png"));
            camera=player=new P(0,-Town.Edge+6);
            Draw(size,mouse,true);
            Screenshot(size.Width,size.Height,Path.Combine(Path.GetDirectoryName(preview)??"",Path.GetFileNameWithoutExtension(preview)+"-forest.png"));
            Reset();enemies.Clear();shards=3;stardust.Clear();
            camera=player=Town.Exit+new P(-3,4);
            Draw(size,mouse,true);
            Screenshot(size.Width,size.Height,Path.Combine(Path.GetDirectoryName(preview)??"",Path.GetFileNameWithoutExtension(preview)+"-gate.png"));
            // Simulate enemies that have walked behind and in front of the gate.
            P behind=Town.Exit+FromScreen(new P(0,-2.6f));
            P front=Town.Exit+FromScreen(new P(-1,1));
            enemies.Add(new Enemy(behind.X,behind.Z,8,MonsterKind.Golem));
            enemies.Add(new Enemy(front.X,front.Z));
            Draw(size,mouse,true);
            Screenshot(size.Width,size.Height,Path.Combine(Path.GetDirectoryName(preview)??"",Path.GetFileNameWithoutExtension(preview)+"-layers.png"));
            enemies.Clear();
            player=Town.Exit;AwakenWarden();
            for(int i=0;i<43;i++)Step(.04f,new P(),false,false,false,false);
            Draw(size,mouse,true);
            Screenshot(size.Width,size.Height,Path.Combine(Path.GetDirectoryName(preview)??"",Path.GetFileNameWithoutExtension(preview)+"-boss.png"));
            VerifyDepartureFrames(size,mouse);
            PrepareCombatPreview();
            HurtEnemy(new Enemy(37.8f,12.6f),3);
            HurtEnemy(new Enemy(34.3f,13.2f),3);
            clock=.47f;dashCooldown=RollCooldown*.55f;
            Draw(size,mouse,true);
            Screenshot(size.Width,size.Height,Path.Combine(Path.GetDirectoryName(preview)??"",Path.GetFileNameWithoutExtension(preview)+"-combat.png"));
            if(glGetError()!=0)throw new InvalidOperationException("OpenGL draw error");
            File.WriteAllText(preview+".log",Renderer+" / "+Environment.ProcessorCount+" logical CPUs / "+probeMs.ToString("F2")+" ms per frame / cap "+FrameLimit+Environment.NewLine+"PASS: vaults and frame limits, centered window startup and F11 restore, "+size.Width+"x"+size.Height+", scene "+sceneSize.Width+"x"+sceneSize.Height+", OpenGL scenes, movement, collision, stick mapping, roll distance, offscreen waves, warden battle, stopped waves, interrupted charge, ascent and disappearance, coin drops and pickup, free attacks and mobility, casting pose, single-target fireball arc, area storm, three-second freeze, expanded map, scattered stars and coin chests, extraction.");
            benchFrames=1;return false;
        }
        
        MonitorPerformance(time,active);
        Pad.State pad=new Pad.State();
        if(active&&(padConnected||time>=nextPadProbe))
        {
            padConnected=Pad.Read(out pad);
            if(!padConnected)nextPadProbe=time+.8;
        }
        ushort buttons=pad.Buttons, edge=(ushort)(buttons&~lastButtons);
        lastButtons=buttons;
        if(!active){edge=0;pad=new Pad.State();buttons=0;}
        P stick=Pad.Stick(pad.LX,pad.LY), look=Pad.Stick(pad.RX,pad.RY);
        bool leftTrigger=pad.LT>45;
        bool triggerPressed=leftTrigger&&!lastLeftTrigger;
        lastLeftTrigger=leftTrigger;
        if(stick.Length>0||look.Length>0||edge!=0||pad.RT>32||leftTrigger)usingPad=true;
        if(pressed.Count>0||mouseHeld||(active&&mouse!=lastMouse))usingPad=false;
        lastMouse=mouse;
        if(Tap(Keys.Escape)||(edge&0x10)!=0)
        {
            if(!won&&!dead)pause=!pause;
        }
        if((pause||won||dead)&&(Tap(Keys.Enter)||(edge&0x1000)!=0))
        {
            if(pause)pause=false;else Reset();
        }
        if((won||dead||pause)&&(Tap(Keys.R)||(edge&0x8000)!=0))Reset();
        if((won||dead||pause)&&Tap(Keys.Q))return true;
        if(active&&!pause&&!won&&!dead&&departing)TickDeparture(dt);
        else if(active&&!pause&&!won&&!dead)
        {
            P move=new P(Key(Keys.D,Keys.A),Key(Keys.S,Keys.W));
            if(move.Length>0)move=move.Unit;else move=stick;
            if(usingPad)
            {
                if(look.Length>.01f)aim=FromScreen(look).Unit;
                else if(move.Length>.01f&&!sprinting)aim=FromScreen(move).Unit;
            }
            else
            {
                P mouseDirection=MouseWorld(size,mouse,.85f)-player;
                if(mouseDirection.Length>.20f)aim=mouseDirection.Unit;
            }
            Spell skill=Tap(Keys.D1)||Tap(Keys.NumPad1)||(edge&0x0200)!=0?Spell.Fireball:
                Tap(Keys.D2)||Tap(Keys.NumPad2)||triggerPressed?Spell.Freeze:
                Tap(Keys.D3)||Tap(Keys.NumPad3)||(edge&0x4000)!=0?Spell.Storm:Spell.None;
            P target=usingPad?player+aim*6.25f:MouseWorld(size,mouse,0);
            Step(dt,FromScreen(move),(buttons&0x0100)!=0||keys.Contains(Keys.ShiftKey),
                Tap(Keys.Space)||(edge&0x2000)!=0,mouseHeld||pad.RT>34,
                Tap(Keys.E)||(edge&0x1000)!=0,skill,target);
        }
        if(!departing||active&&!pause&&!won)wind+=dt;
        Draw(size,mouse,time>=nextHud);
        if(time>=nextHud)nextHud=time+.049f;
        SwapBuffers(Dc);
        return false;
    }
    P MouseWorld(Size size,Point mouse,float height)
    {
        float unit=2*HalfView/size.Height;
        P delta=new P((mouse.X-size.Width*.5f)*unit,((mouse.Y-size.Height*.5f)*unit+CP*(height-.35f))/SP);
        return camera+FromScreen(delta);
    }
    void Step(float dt,P move,bool sprint,bool dodge,bool cast,bool interact,Spell skill=Spell.None,P target=default(P))
    {
        if(departing){TickDeparture(dt);return;}
        shake=Math.Max(0,shake-dt*.95f);
        clock+=dt;elapsed+=dt;dashCooldown=Math.Max(0,dashCooldown-dt);invuln-=dt;healthFlash-=dt;
        if(repel>0){move=new P();dodge=false;cast=false;skill=Spell.None;interact=false;}
        bool canCancel=casting==Spell.None||casting==Spell.Bolt;
        if(dodge&&canCancel&&dashCooldown<=.10f)
        {
            bufferedDirection=move.Length>.1f?move.Unit:aim;
            rollBuffered=true;
        }
        if(!canCancel)rollBuffered=false;
        if(rollBuffered&&dashCooldown<=0)
        {
            rollBuffered=false;
            casting=Spell.None;
            dash=RollDuration;dashCooldown=RollCooldown;invuln=Math.Max(RollDuration,invuln);
            dashDirection=bufferedDirection;
            vaultStart=player;
            vaultTravel=RollDistance;
            // A narrow gap between a fence and a second obstacle can still be a safe landing.
            while(vaultTravel>1&&town.Blocks(player+dashDirection*vaultTravel,.32f))vaultTravel-=.04f;
            vaultHeight=town.VaultHeight(player,dashDirection*vaultTravel,.31f);
            Play(Sounds.Dash);
            Burst(player,.2f,0xb0ffdf,12);
        }
        moving=move.Length>.05f||dash>0;
        sprinting=sprint&&moving&&dash<=0&&casting==Spell.None;
        if(repel>0)
        {
            float step=Math.Min(dt,repel);
            repel-=step;
            Move(ref player,repelDir*(step*12),.31f);
        }
        else if(dash>0)
        {
            // Integrate a linearly decreasing speed without changing total travel.
            float portion=Math.Min(dt,dash)/RollDuration;
            float travel=RollDistance*portion*(.55f+.9f*(dash/RollDuration-portion*.5f));
            dash=Math.Max(0,dash-dt);
            if(vaultHeight>0)
            {
                float progress=1-dash/RollDuration;
                player=vaultStart+dashDirection*(vaultTravel*progress);
            }
            else Move(ref player,dashDirection*travel,.31f);
        }
        else Move(ref player,move*(dt*(sprinting?6.5f:4.2f)),.31f);
        if(moving)gait+=dt*(sprinting?14:10);
        TickCasting(dt,cast,skill,target);
        TickSpells(dt);
        if(interact&&!(dash>0&&vaultHeight>0))
        {
            if((player-Town.Exit).Length<1.7f)
            {
                if(warden!=null)Say("卫将封锁了星门");
                else if(shards>=3&&!gateCleared)AwakenWarden();
                else if(gateCleared){if(extraction<=0){extraction=ChargeDuration;noticeUntil=0;Play(Sounds.Gather);}}
                else Say("需要 3 枚星屑才可启动");
            }
            else
            {
                Cache cache=Closest();
                if(cache!=null)
                {
                    cache.Open=true;Play(Sounds.Collect);
                    goldCount+=3;Say("金币  +3");
                    Burst(cache.At,.65f,Purple,15);
                }
            }
        }
        if(extraction>0)
        {
            if((player-Town.Exit).Length>1.8f){extraction=0;StopGathering();Say("撤离中断");}
            else {extraction-=dt;if(extraction<=0){BeginDeparture();return;}}
        }
        for(int i=bolts.Count-1;i>=0;i--)
        {
            Bolt bolt=bolts[i];P ahead=bolt.At+bolt.Velocity*dt;
            bool strike=town.Blocks(ahead,.11f,.80f)||town.Blocks((ahead+bolt.At)*.5f,.11f,.80f);
            if(!strike)
                foreach(var slime in enemies)
                {
                    float hitRadius=slime==warden?1.18f:.59f;
                    if(slime.Hp<=0||(slime.At-ahead).Length>hitRadius&&(slime.At-(ahead+bolt.At)*.5f).Length>hitRadius)continue;
                    HurtEnemy(slime,1);strike=true;Play(Sounds.Hit);
                    if(slime!=warden&&slime.Hp>0&&clock>=slime.ThawAt)Move(ref slime.At,bolt.Velocity.Unit*.24f,.38f);
                    break;
                }
            bolt.At=ahead;bolt.Life-=dt;
            if(strike||bolt.Life<=0){if(strike)Burst(ahead,.82f,Gold,7);bolts.RemoveAt(i);}
        }
        if(!won)TickReinforcements();
        TickMonsters(dt);
        if(!dead){CollectCoins();CollectStars();}
        for(int i=sparks.Count-1;i>=0;i--)
        {
            Spark p=sparks[i];p.At+=p.Velocity*dt;p.Height+=p.Up*dt;p.Up-=dt*4.4f;p.Life-=dt;
            if(p.Life<=0||p.Height<.04f)sparks.RemoveAt(i);
        }
        camera+=(player-camera)*(1-(float)Math.Exp(-dt*12));
    }
    void Move(ref P start,P offset,float r)
    {
        P slide=new P(start.X+offset.X,start.Z);
        if(!town.Blocks(slide,r))start=slide;
        slide=new P(start.X,start.Z+offset.Z);
        if(!town.Blocks(slide,r))start=slide;
    }
    Cache Closest()
    {
        Cache closest=null;float best=1.62f;
        foreach(var cache in town.Caches)
        {
            float d=(cache.At-player).Length;
            if(!cache.Open&&d<best){closest=cache;best=d;}
        }
        return closest;
    }
    void StopGathering(){if(sounds!=null)sounds.StopGathering();}
    void Play(int sound){if(sounds!=null&&preview==null)sounds.Play(sound);}
    void Say(string text){notice=text;noticeUntil=clock+2.5f;}
    void Burst(P at,float h,int c,int count)
    {
        for(int i=0;i<count;i++)
        {
            float a=(float)random.NextDouble()*Tau,s=.3f+(float)random.NextDouble()*2.1f;
            float life=.22f+(float)random.NextDouble()*.42f;
            sparks.Add(new Spark{At=at,Velocity=new P(Cos(a)*s,Sin(a)*s),Life=life,Max=life,Height=h,Up=1+(float)random.NextDouble()*2.3f,Color=c});
        }
    }
    void VerifyVaults()
    {
        P north=new P(0,-1);
        foreach(int fps in new[]{60,120})
        {
            Reset();enemies.Clear();
            player=new P(6,-29);
            for(int i=0;i<fps/2;i++)Step(1f/fps,north,false,false,false,false);
            if(player.Z< -29.80f)throw new Exception("Walking crossed fence");
            player=new P(6,-29);dashCooldown=0;aim=north;
            for(int i=0;i<fps/2;i++)Step(1f/fps,new P(),false,i==0,false,false);
            if(Math.Abs(player.Z+31.4f)>.001f||town.Blocks(player,.31f))throw new Exception("Fence vault landing");
        }
        if(town.VaultHeight(new P(6,5.1f),new P(0,RollDistance),.31f)>0)
            throw new Exception("Vault landed inside garden bed");
        player=new P(6,5.1f);aim=new P(0,1);dashCooldown=0;
        for(int i=0;i<25;i++)Step(1f/60,new P(),false,i==0,false,false);
        if(player.Z<=6.5f||town.Blocks(player,.31f))throw new Exception("Garden fence safe landing");
        if(town.VaultHeight(new P(-10.8f,4.6f),new P(0,RollDistance),.31f)<=0)
            throw new Exception("Bench vault");
        Reset();
    }
    void Verify()
    {
        if(Pad.Stick(300,300).Length!=0||Pad.Stick(32767,0).X<.99f||Pad.Stick(0,32767).Z>-.99f)
            throw new InvalidOperationException("Xbox stick check failed");
        if(!town.Blocks(new P(7.6f,-7.9f),.31f)||town.Blocks(Town.Start,.31f))
            throw new InvalidOperationException("Map collision check failed");
        P start=player;
        Step(.04f,new P(1,0),false,false,true,false);
        if(player.X<=start.X||casting!=Spell.Bolt||bolts.Count!=0||mana!=100)
            throw new InvalidOperationException("Basic attack windup or free attack check failed");
        for(int i=0;i<3;i++)Step(.04f,new P(),false,false,false,false);
        if(bolts.Count!=1||CastPose()<=0||mana!=100)throw new InvalidOperationException("Basic attack release pose check failed");
        Step(.016f,new P(1,0),false,true,true,false);
        if(dash<=0||casting!=Spell.None||bolts.Count!=1)throw new Exception("Roll after bolt release");
        Reset();
        Step(.016f,new P(),false,false,true,false);
        Step(.016f,new P(1,0),false,true,true,false);
        if(dash<=0||casting!=Spell.None||bolts.Count!=0||invuln<=0)throw new Exception("Roll during bolt windup");
        for(int i=0;i<22;i++)Step(.016f,new P(),false,false,true,false);
        if(casting!=Spell.Bolt||bolts.Count!=0)throw new Exception("Resume held attack");
        dashCooldown=.09f;
        Step(.02f,new P(-1,0),false,true,true,false);
        if(dash>0)throw new Exception("Early buffered roll");
        for(int i=0;i<4;i++)Step(.02f,new P(),false,false,true,false);
        if(dash<=0||dashDirection.X>-.99f)throw new Exception("Buffered roll direction");
        Reset();
        mana=0;manaQuiet=1;
        Step(.04f,new P(1,0),true,true,false,false);
        if(dash<=0||invuln<=0||mana!=0)throw new InvalidOperationException("Free dash check failed");
        Reset();
        mana=0;manaQuiet=1;
        Step(.04f,new P(1,0),true,false,false,false);
        if(!sprinting||mana!=0)throw new InvalidOperationException("Free sprint check failed");
        VerifySpells();
        VerifyMonsters();
        VerifyVaults();
        if(SelectLimit("GPU",6)!=120||SelectLimit("GPU",11)!=60||SelectLimit("GDI Generic",4)!=60)
            throw new Exception("Automatic frame limit selection");
        VerifyWaves();
        VerifyCoins();
        Reset();
        enemies.Clear();
        for(int i=0;i<12;i++)Step(.031f,new P(1,0),false,i==0,false,false);
        if(dash>0||dashCooldown<=0||Math.Abs((player-Town.Start).Length-RollDistance)>.002f)
            throw new InvalidOperationException("Roll travel or duration check failed");
        Step(.02f,new P(),false,true,false,false);
        if(dash>0)throw new InvalidOperationException("Dodge bypassed cooldown");
        for(int i=0;i<24;i++)Step(.02f,new P(),false,false,false,false);
        Step(.02f,new P(),false,true,false,false);
        if(dash<=0)throw new InvalidOperationException("Dodge failed after cooldown");
        foreach(float z in new[]{-42f,-30.2f})
            if(town.Blocks(new P(2.45f,z),.31f)||!town.Blocks(new P(Town.OrchardLeft,z),.31f))
                throw new Exception("Orchard fence clearance");
        if(town.Blocks(new P(-34.1f,3.0f),.31f)||town.Blocks(Town.Exit,.31f)||
            !town.Blocks(new P(32,16.8f),.31f)||town.Blocks(new P(0,-36),.31f)||
            town.Blocks(new P(50,0),.31f)||!town.Blocks(new P(54,0),.31f))
            throw new InvalidOperationException("Expanded area collision check failed");
        Reset(); player=enemies[0].At;
        for(int i=0;i<22;i++)Step(.016f,new P(),false,false,false,false);
        Step(.016f,new P(),false,false,false,false);
        if(hp!=4)throw new InvalidOperationException("Damage check failed");
        Reset();
        enemies.Clear();
        hp=3;
        player=town.Caches[0].At;
        for(int i=0;i<2;i++)Step(.016f,new P(),false,false,false,true);
        if(hp!=3||goldCount!=3||shards!=0)throw new InvalidOperationException("Coin chest check failed");
        for(int run=0;run<32;run++)
        {
            player=Town.Start;ScatterStars();
            if(stardust.Count!=3||Quadrant(stardust[0])==Quadrant(stardust[1])||
               Quadrant(stardust[0])==Quadrant(stardust[2])||Quadrant(stardust[1])==Quadrant(stardust[2]))throw new Exception("Star distribution");
            foreach(P p in stardust)
                if(navDistance[Cell(p)]<0||town.Blocks(p,1.65f))throw new Exception("Unreachable star");
        }
        for(int i=0;i<3;i++)
        {
            player=stardust[0];
            Step(.016f,new P(),false,false,false,false);
        }
        if(shards!=3||stardust.Count!=0)throw new Exception("Automatic star pickup");
        player=Town.Exit; enemies.Clear();
        Step(.016f,new P(),false,false,false,true);
        VerifyWarden();
        VerifyDeparture();
        Reset();
        aim=new P(.23f,.97f).Unit;
        wind=1.1f;
        if(glGetError()!=0)throw new InvalidOperationException("OpenGL initialization error");
    }


    void Draw(Size size,Point mouse,bool updateHud)
    {
        sceneSize=BeginScene(size);
        glViewport(0,0,sceneSize.Width,sceneSize.Height);
        glClearColor(.73f,.82f,.63f,1);glClear(0x4100);
        if(departing){DrawDeparture(size,updateHud);return;}
        glEnable(Depth); glDisable(Blend);
        Projection(HalfView*size.Width/size.Height,HalfView,-75,75);
        glRotatef(Pitch,1,0,0);glRotatef(Yaw,0,1,0);
        glTranslatef(-camera.X+shake*Sin(clock*113),-.35f,-camera.Z+shake*Cos(clock*157));
        float extent=HalfView*size.Width/size.Height;
        float visibleX=C*extent+S*HalfView/SP,visibleZ=S*extent+C*HalfView/SP;
        town.DrawMap(map,camera,visibleX,visibleZ,wind);
        town.DrawCaches(wind);
        foreach(var enemy in enemies)if(enemy.Hp>0&&BehindGate(enemy))DrawEnemy(enemy);
        DrawPortal();
        DrawSpells();
        foreach(var enemy in enemies)if(enemy.Hp>0&&!BehindGate(enemy))DrawEnemy(enemy);
        DrawCoins();
        DrawStars();
        DrawEnemyShots();
        if(extraction>0)DrawGathering(ChargeDuration-extraction,1);
        DrawWizard();
        DrawFeedback();
        foreach(var bolt in bolts)
        {
            for(int j=3;j>=0;j--)
            {
                P p=bolt.At-bolt.Velocity*(j*.010f);
                float r=.155f-j*.025f;
                Orb(p.X,.87f,p.Z,r,r,r,j==0?0xfff3b5:0xeab2df,9,5);
            }
        }
        foreach(var spark in sparks)
        {
            float r=.03f+.053f*spark.Life/spark.Max;
            Orb(spark.At.X,spark.Height,spark.At.Z,r,r,r,spark.Color,6,4);
        }
        town.DrawWeather(camera,visibleX,visibleZ,wind,Yaw,Pitch);
        DrawAmbient();
        DrawSunlight(size);
        if(Aiming)DrawAim(size,mouse);
        ResolveScene(size);
        DrawHud(size,updateHud);
    }
    void DrawAim(Size size,Point mouse)
    {
        float unit=size.Height/(2*HalfView);
        P relative=player-camera;
        float x=size.Width*.5f+unit*(C*relative.X+S*relative.Z);
        float y=size.Height*.5f+unit*(SP*(C*relative.Z-S*relative.X)-CP*.50f);
        P direction=casting==Spell.Bolt&&!released?castAim:aim;
        P heading=new P(C*direction.X+S*direction.Z,SP*(C*direction.Z-S*direction.X)).Unit;
        float scale=Math.Max(1,size.Height/760f);
        Projection(size.Width*.5,size.Height*.5,-1,1);
        glTranslatef(-size.Width*.5f,size.Height*.5f,0);glScalef(1,-1,1);
        glPushMatrix();
        glTranslatef(x+heading.X*unit*1.28f,y+heading.Z*unit*1.28f,0);
        glRotatef((float)(Math.Atan2(heading.Z,heading.X)*360/Tau),0,0,1);
        glScalef(scale,scale,1);
        // Dark keyline stays visible on grass, white core stays visible over spells.
        for(int pass=0;pass<2;pass++)
        {
            float b=pass==0?3:0;
            Color(pass==0?0x18283c:0xffe274);
            glBegin(Triangles);
            for(int side=-1;side<=1;side+=2)
            {
                V(12+b,0,0);V(-6-b,(9+b)*side,0);V(-1-b,0,0);
            }
            glEnd();
        }
        glPopMatrix();
        if(usingPad)
        {
            P offset=ClampTarget(player+aim*6.25f)-camera;
            mouse=new Point((int)(size.Width*.5f+unit*(C*offset.X+S*offset.Z)),
                (int)(size.Height*.5f+unit*(SP*(C*offset.Z-S*offset.X)+CP*.35f)));
        }
        if(mouse.X<0||mouse.Y<0||mouse.X>=size.Width||mouse.Y>=size.Height)return;
        glTranslatef(mouse.X,mouse.Y,0);glScalef(scale,scale,1);
        glRotatef(90,1,0,0);
        Ring(0,0,0,13,5,0x17273c);
        Ring(0,0,0,11.5f,2,0xfffbe4);
        Disc(0,0,0,3.6f,3.6f,0x17273c);
        Disc(0,0,0,2,2,0xffdb63);
        for(int i=0;i<4;i++)
        {
            glRotatef(90,0,1,0);
            Jewel(0,14,3.5f,6,0x162337,1);
            Jewel(0,14,1.8f,4,0xffdc63,1);
        }
    }

    void DrawWizard()
    {
        float x=player.X,z=player.Z;
        if(!departing)
        {
            Shadow(x,z,.55f,.46f,.083f,1.85f);
            glEnable(Blend);glDepthMask(0);
            Ring(x,.093f,z,.69f,.036f,0xffebae,.83f);
            glDepthMask(1);glDisable(Blend);

            if(invuln>0&&dash<=0&&((int)(invuln*22))%3==1)return;
        }
        float pose=departing?0:CastPose();
        P facing=dash>0?dashDirection:casting==Spell.None?aim:castAim;
        float wave=moving?Sin(gait):0;
        float bob=moving?.05f*Math.Abs(wave):.015f*Sin(wind*3);
        glPushMatrix();glTranslatef(x,bob,z);
        if(departing)PoseFlight();
        glRotatef((float)(Math.Atan2(facing.X,facing.Z)*360/Tau),0,1,0);
        if(dash>0)
        {
            float progress=1-dash/RollDuration;
            float tuck=Sin(progress*Tau*.5f);
            float lift=vaultHeight>0?(vaultHeight+.21f)*Math.Min(1,tuck*2.3f):0;
            glTranslatef(0,1.02f+.13f*tuck+lift,0);
            glRotatef(360*progress,1,0,0);
            glScalef(1,1-.24f*tuck,1);
            glTranslatef(0,-1.02f,0);
        }
        glRotatef(13*pose,1,0,0);
        Orb(-.21f,.19f+Math.Max(0,wave)*.13f,.11f+wave*.16f,.16f,.18f,.23f,0x55475e);
        Orb(.21f,.19f+Math.Max(0,-wave)*.13f,.11f-wave*.16f,.16f,.18f,.23f,0x55475e);
        Frustum(0,.29f,-.035f,.44f,.31f,.48f,0x716391,14);
        Orb(0,.60f,0,.38f,.31f,.28f,0x8675aa);
        Frustum(0,.40f,-.035f,.402f,.385f,.086f,0x9f89bc,14);
        Orb(0,.79f,-.21f,.31f,.34f,.18f,0x8b6e60);
        Orb(0,.82f,-.33f,.27f,.19f,.063f,0xc19878);
        glPushMatrix();
        glTranslatef(-.32f,.74f,0);
        glRotatef(-52*LiftPose,0,0,1);
        glTranslatef(.32f,-.74f,0);
        Orb(-.36f,.60f,.097f,.14f,.20f,.145f,0x8071a5);
        
        Orb(-.37f,.48f,.18f,.11f,.12f,.11f,0xf1bd9c);
        
        glPopMatrix();
        Orb(0,.79f,.07f,.35f,.133f,.29f,0xd78c78);
        Orb(-.23f,.70f,.29f,.102f,.17f,.064f,0xdd9980);
        Orb(.066f,.789f,.345f,.075f,.07f,.042f,0xffd190);
        Orb(0,1.081f,0,.365f,.334f,.342f,0xf4c8a4,16,9);
        Orb(0,1.189f,-.102f,.391f,.267f,.27f,0x785d50,15,8);
        Orb(-.14f,1.272f,.23f,.207f,.126f,.133f,0x96735e,12,6);
        Orb(.22f,1.245f,.207f,.117f,.138f,.102f,0x96735e,12,6);
        Orb(-.346f,1.061f,-.002f,.09f,.101f,.079f,0xedb49c);
        Orb(.346f,1.061f,-.002f,.09f,.101f,.079f,0xedb49c);
        for(int i=-1;i<=1;i+=2)
        {
            Orb(i*.119f,1.105f,.32f,.048f,.061f,.026f,0x3f384a,10,6);
            Orb(i*.119f-.014f,1.129f,.342f,.013f,.015f,.009f,0xfff1cf,7,4);
            Orb(i*.225f,1.034f,.282f,.062f,.036f,.023f,0xe8a296,10,5);
        }
        Orb(0,1.007f,.329f,.047f,.018f,.014f,0xa46a68,9,5);
        Orb(-.014f,1.370f,-.015f,.65f,.096f,.52f,0x706396,20,8);
        Frustum(-.026f,1.365f,-.015f,.428f,.357f,.181f,0x8b7aaf,18,-.038f);
        Frustum(-.064f,1.527f,-.015f,.357f,.331f,.105f,0xdcae85,18,-.016f);
        Frustum(-.08f,1.63f,-.015f,.331f,.200f,.32f,0x907caf,18,-.12f);
        Frustum(-.20f,1.95f,-.015f,.200f,.11f,.19f,0x917db1,14,-.17f);
        Frustum(-.37f,2.14f,-.015f,.11f,0,.10f,0xa08abc,12,-.16f);
        Orb(-.52f,2.23f,-.015f,.064f,.066f,.064f,0xf6d78d,10,6);
        Box(.048f,1.53f,.332f,.17f,.125f,.071f,0xf0d098);
        Box(.048f,1.554f,.372f,.094f,.077f,.022f,0x786382);
        glPushMatrix(); glTranslatef(.30f,.69f,.065f);
        glRotatef(71*pose,1,0,0); glRotatef(-21*pose+38*LiftPose,0,0,1);
        glTranslatef(-.30f,-.69f,-.065f);
        Orb(.37f,.60f,.125f,.14f,.19f,.14f,0x8071a5);
        Orb(.40f,.52f,.24f,.12f,.12f,.115f,0xf1bd9c);
        glTranslatef(.53f,.25f,.29f);glRotatef(-20,0,0,1);
        Frustum(0,0,0,.053f,.046f,.91f,0x9b7056,8);
        Frustum(0,.77f,0,.077f,.071f,.15f,0xe3b776,8);
        int glow=casting==Spell.None||casting==Spell.Bolt?0xf5cf9b:SpellColors[(int)casting-2];
        Orb(0,1.02f,0,.121f+Math.Abs(pose)*.057f,.152f+Math.Abs(pose)*.05f,.115f,glow,9,5);
        Orb(0,1.05f,.02f,.084f,.098f,.091f,0xfbf0b6,9,5);
        glPopMatrix();glPopMatrix();
    }
    // The clock face uses local X/Z coordinates. Its geometry never blocks a combatant.
    static void Jewel(float x,float z,float w,float h,int color,float alpha)
    {
        Color(color,1,alpha);glBegin(Quads);
        Quad(x-w,0,z,x,0,z-h,x+w,0,z,x,0,z+h);
        glEnd();
    }

    static bool BehindGate(Enemy enemy)
    {
        P d=enemy.At-Town.Exit;
        float depth=C*d.Z-S*d.X;
        return enemy.Kind!=MonsterKind.Warden&&depth<0&&depth>-9&&Math.Abs(C*d.X+S*d.Z)<4;
    }

    void DrawPortal()
    {
        P p=Town.Exit;
        if(OutsideView(p,11))return;
        bool locked=warden!=null,ready=shards>=3&&!locked;
        int light=locked?0xff693b:ready?0x83e1d6:0xb2a0d8;
        int deep=locked?0x581827:ready?0x005383:0x41238a;
        float pulse=.5f+.5f*Sin(wind*3),t=wind*(ready?.46f:.2f);
        glEnable(Blend);glDepthMask(0);
        Disc(p.X,.089f,p.Z,1.68f,1.68f,light,.22f+.15f*pulse);
        Ring(p.X,.093f,p.Z,1.68f,.075f,light,1,64);
        Ring(p.X,.095f,p.Z,1.58f-.65f*pulse,.035f,light,.67f,64);
        // The upright ring overlays enemies behind it, but does not write depth.
        glDisable(Depth);
        glPushMatrix();glTranslatef(p.X,0,p.Z);glRotatef(-(departing?shotYaw:Yaw),0,1,0);
        glTranslatef(0,2.38f+.035f*Sin(wind*1.5f),-1.32f);
        glRotatef(departing?59+26*Ease(0,.86f,flight):59,1,0,0);
        float size=.74f*(departing?1-Ease(.06f,.86f,flight):1);
        glScalef(size,size,size);
        float opacity=locked?.31f:.84f;
        // Layered luminous rim and a spiral of falling stars.
        for(int j=0;j<4;j++)Ring(0,0,0,3.27f+j*.073f,.082f,light,(4-j)*.02f*opacity,80);
        glBegin(Fan);Color(0x0e1035,1,opacity);V(0,0,0);
        Color(deep,1,opacity);
        for(int j=0;j<=80;j++){float a=Tau*j/80;V(2.72f*Cos(a),0,2.72f*Sin(a));}
        glEnd();
        glBegin(Quads);
        for(int arm=0;arm<5;arm++)
            for(int j=0;j<48;j++)
            {
                float v=j/48f,r=.23f+2.44f*v,a=t+arm*Tau/5+v*3.7f;
                float b=a+3.7f/48,r2=r+2.44f/48,w=.04f+.65f*v;
                Color(light,1,opacity*(.15f+.39f*v));
                V(r*Cos(a),0,r*Sin(a));V(r2*Cos(b),0,r2*Sin(b));
                Color(light,1,0);
                V(r2*Cos(b+w),0,r2*Sin(b+w));V(r*Cos(a+w),0,r*Sin(a+w));
            }
        glEnd();
        for(int j=0;j<24;j++)
        {
            float r=2.56f*((j*.613f+100-(t*.13f)%1)%1),a=j*2.4f+t;
            float k=j%7==0?.063f:.026f;
            Jewel(Cos(a)*r,Sin(a)*r,k,k*1.5f,0xffffff,opacity);
        }
        Ring(0,0,0,3.27f,.63f,0x172844,1,80);
        Ring(0,0,0,3.26f,.09f,0xb69462,1,80);
        Ring(0,0,0,3.17f,.04f,0xffedb4,.65f,80);
        Ring(0,0,0,2.83f,.055f,Gold,.75f,80);
        Ring(0,0,0,2.69f,.095f,light,1,80);
        for(int j=0;j<60;j++)
        {
            glPushMatrix();glRotatef(j*6+wind*3,0,1,0);
            Jewel(0,2.98f,j%5==0?.096f:.033f,j%5==0?.16f:.082f,j%5==0?light:Gold,1);
            glPopMatrix();
        }
        for(int j=-1;j<=1;j++)
        {
            glPushMatrix();glRotatef(j*49,0,1,0);glTranslatef(0,0,-.83f);glScalef(.74f,1,.74f);
            Jewel(0,-3.18f,.46f,.76f,0x8f5928,1);
            Jewel(0,-3.21f,.39f,.67f,Gold,1);
            Jewel(0,-3.22f,.28f,.49f,0x16304e,1);
            Jewel(0,-3.22f,.18f,.36f,j+1<shards?light:0x566482,1);
            glPopMatrix();
        }
        if(!locked)
        {
            glScalef(.6f,.6f,.6f);
            Jewel(0,0,.2f,1.03f,light,1);
            Jewel(0,0,.94f,.18f,light,1);
            Jewel(0,0,.29f,.64f,0xffffff,1);
            Jewel(0,0,.54f,.24f,0xffffff,1);
        }
        glPopMatrix();
        glEnable(Depth);glDepthMask(1);glDisable(Blend);
    }
    void DrawAmbient()
    {
        for(int i=0;i<28;i++)
        {
            float x=(i*13.313f)%39-19.5f+Sin(wind*.41f+i*.7f)*.7f;
            float z=(i*6.459f)%34-17+Cos(wind*.38f+i)*.5f;
            if(Math.Abs(x-camera.X)>17||Math.Abs(z-camera.Z)>12)continue;
            Orb(x,1.15f+.62f*Sin(wind*.91f+i),z,.030f,.023f,.039f,i%3==0?0xf3bbad:0xffe3a7,6,4);
        }
    }
    bool fullOverlay;
    void DrawHud(Size size,bool update)
    {
        int bitmapW=Math.Min(size.Width,1920),bitmapH=Math.Max(1,(int)((double)bitmapW*size.Height/size.Width));
        if(overlay==null||overlay.Width!=bitmapW||overlay.Height!=bitmapH)
        {
            if(overlay!=null)overlay.Dispose();
            overlay=new Bitmap(bitmapW,bitmapH,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            uploaded=false;
        }
        glBindTexture(Texture,ui);
        if(update||!uploaded)
        {
            using(Graphics g=Graphics.FromImage(overlay))
            {
                g.Clear(System.Drawing.Color.Transparent);
                float scale=Math.Min(bitmapW/1024f,bitmapH/760f);
                g.ScaleTransform(scale,scale);
                hud.Paint(g,bitmapW/scale,bitmapH/scale,this,scale);
            }
            // Only modal screens, damage borders and the exit pointer can touch the middle.
            bool full=departing||pause||dead||won||healthFlash>0||shards>=3;
            int band=(int)Math.Ceiling(244*Math.Min(bitmapW/1024f,bitmapH/760f));
            Upload(overlay,!uploaded,full||fullOverlay?0:band);
            fullOverlay=full;uploaded=true;
        }
        glDisable(Depth); glEnable(Blend);glEnable(Texture);
        Projection(1,1,-1,1);
        Color(0xffffff);
        glBegin(Quads);
        glTexCoord2f(0,0); V(-1,1,0);glTexCoord2f(1,0);V(1,1,0);
        glTexCoord2f(1,1); V(1,-1,0);glTexCoord2f(0,1);V(-1,-1,0);
        glEnd();
        glDisable(Texture);glDisable(Blend);
    }
    sealed class Hud : IDisposable
    {
        readonly Font small=new Font("Microsoft YaHei UI",12,FontStyle.Regular,GraphicsUnit.Pixel);
        readonly Font body=new Font("Microsoft YaHei UI",15,FontStyle.Regular,GraphicsUnit.Pixel);
        readonly Font label=new Font("Microsoft YaHei UI",14,FontStyle.Bold,GraphicsUnit.Pixel);
        readonly Font title=new Font("Microsoft YaHei UI",36,FontStyle.Bold,GraphicsUnit.Pixel);
        
        readonly Font mono=new Font("Consolas",13,FontStyle.Bold,GraphicsUnit.Pixel);
        readonly StringFormat middle=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center};
        internal void Paint(Graphics gfx,float w,float h,Expedition e,float resolution)
        {
            if(pixelScale!=resolution){ClearLabels();pixelScale=resolution;}
            gfx.SmoothingMode=SmoothingMode.AntiAlias;
            gfx.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            if(e.departing){if(e.won||e.pause)Modal(gfx,w,h,e);return;}
            for(int i=0;i<5;i++)Heart(gfx,43+i*24,40,9,i<e.hp?0xff605c:0x68767c);
            using(var outline=Path(33,58,116,6,3))
            using(var edge=new Pen(DrawingColor(Ink,210),2))
                gfx.DrawPath(edge,outline);
            if(e.mana>0)Round(gfx,33,58,116*e.mana/100,6,0x61e2ff,255,3);
            Star(gfx,41,90,8,Gold);
            Text(gfx,e.warden!=null?"击败刻轮卫将":e.extraction>0?"留在星门阵内":e.gateCleared?"重新启动星门":e.shards>=3?"前往东南湖滨的星门":"靠近拾取 3 枚星屑",body,Cream,57,79);
            Circle(gfx,w-121,39,9,0x543d29);
            Circle(gfx,w-121,39,7,0xffc342);
            Circle(gfx,w-121,39,4,0xffe598);
            Text(gfx,"金币  "+e.goldCount,label,Gold,w-104,29);
            Star(gfx,w-121,67,9,Gold);
            Text(gfx,"星屑  "+e.shards+" / 3",label,Cream,w-104,57);
            CardMap(gfx,w-123,h-122,e);
            SkillBar(gfx,w/2,h-97,e);

            string guide=e.usingPad?"左摇杆 移动    右摇杆 瞄准    RT 普攻    RB 奔跑    B 闪避":"WASD 移动    鼠标左键 普攻    Shift 奔跑    空格 闪避";
            Center(gfx,guide,small,0xece9d5,w/2,h-22,452,26);
            bool modal=e.pause||e.won||e.dead;
            if(e.healthFlash>0) using(var pen=new Pen(DrawingColor(0xd66f78,(int)(e.healthFlash*680)),7)) gfx.DrawRectangle(pen,4,4,w-8,h-8);
            if(modal){Modal(gfx,w,h,e);return;}
            if(e.shards>=3&&e.warden==null&&e.OutsideView(Town.Exit,-1))
            {
                P delta=Town.Exit-e.camera;
                float dx=C*delta.X+S*delta.Z,dy=(C*delta.Z-S*delta.X)*SP;
                float scale=1/Math.Max(Math.Abs(dx)/(w/2-64),Math.Abs(dy)/(h/2-106));
                float gx=w/2+dx*scale,gy=h/2+dy*scale;
                if(gx>w-241&&gy>h-230)gy=h-251;
                Star(gfx,gx,gy,11,0x6effed);
                Center(gfx,"星门",label,Cream,gx,gy+21,70,23);
            }
            if(e.warden!=null)
            {
                Enemy boss=e.warden;
                float ratio=(float)boss.Hp/boss.MaxHp;
                Center(gfx,ratio<=.5f?"刻轮卫将  ·  过载":"刻轮卫将",label,Cream,w/2,32,320,25);
                Round(gfx,w/2-211,49,422,14,0x281e27,235,7);
                Round(gfx,w/2-208,52,416*ratio,8,ratio<=.5f?0xff5437:0xff9461,255,4);
                Star(gfx,w/2-211,56,8,Gold);Star(gfx,w/2+211,56,8,Gold);
                Center(gfx,boss.Hp+" / "+boss.MaxHp,mono,Cream,w/2,75,116,18);
            }
            string prompt="";
            string interact=e.usingPad?"A":"E";
            float distance=(e.player-Town.Exit).Length;
            if(e.extraction>0)prompt="魔力汇聚中 · "+e.extraction.ToString("0.0")+" 秒";
            else if(distance<1.7f)prompt=e.warden!=null?"星门已封锁":e.gateCleared?interact+"  重新启动星门":e.shards>=3?interact+"  启动星门":"星门需要 3 枚星屑";
            else if(e.Closest()!=null)prompt=interact+"  搜索宝箱";
            if(prompt.Length>0)
            {
                Center(gfx,prompt,label,Cream,w/2,h-165,231,38);
                if(e.extraction>0)Round(gfx,w/2-107,h-146,214*(1-e.extraction/ChargeDuration),3,Mint,255,1);
            }
            if(e.noticeUntil>e.clock)
            {
                Center(gfx,e.notice,body,Gold,w/2,e.warden!=null?102:52,267,36);
            }
        }
        void SkillBar(Graphics g,float center,float y,Expedition e)
        {
            for(int i=0;i<4;i++)
            {
                bool dodge=i==3;
                float x=center-214+i*126,cy=y+20;
                float remaining=dodge?e.dashCooldown:Math.Max(0,e.readyAt[i]-e.clock);
                float duration=dodge?RollCooldown:SpellCooldowns[i];
                float fraction=1-Math.Min(1,remaining/duration);
                bool ready=remaining<=0&&(dodge||e.mana>=SpellCosts[i]);
                int accent=ready?(dodge?0x83f2ce:SpellColors[i]):0xbfbfbf;
                if(dodge&&ready)
                    using(var halo=new Pen(DrawingColor(accent,(int)(55+28*Sin(e.clock*5))),4))
                        g.DrawEllipse(halo,x-27,cy-27,54,54);
                using(var edge=new Pen(DrawingColor(Ink,219),5))
                using(var progress=new Pen(DrawingColor(accent),3))
                {
                    g.DrawEllipse(edge,x-23,cy-23,46,46);
                    if(fraction>0)g.DrawArc(progress,x-23,cy-23,46,46,-90,360*fraction);
                }
                if(remaining>0)
                {
                    float a=Tau*(fraction-.25f);
                    Circle(g,x+Cos(a)*23,cy+Sin(a)*23,3,0xeeeeee);
                }
                DrawIcon(g,x,cy,i,ready);
                string key=dodge?(e.usingPad?"B":"空格"):(e.usingPad?PadSkillKeys[i]:(i+1).ToString());
                string hint=dodge?key+"  "+(ready?"就绪":(Math.Ceiling(remaining*10)/10).ToString("0.0")+"s"):key+"  ·  "+SpellCosts[i]+" MP";
                Text(g,dodge?"闪避":SpellNames[i],label,accent,x+32,y+2);
                Text(g,hint,small,ready?Cream:0xcccccc,x+32,y+22);
            }
        }
        static void DrawIcon(Graphics g,float x,float y,int slot,bool ready)
        {
            var state=g.Save();
            g.TranslateTransform(x,y);
            using(var shape=new GraphicsPath())
            using(var edge=new Pen(DrawingColor(0x263443),4))
            {
                edge.LineJoin=LineJoin.Round;
                if(slot==0)
                {
                    shape.AddBezier(-2,-17,0,-6,-14,-5,-13,4);
                    shape.AddBezier(-13,4,-12,21,13,19,13,3);
                    shape.AddBezier(13,3,13,-2,10,-6,8,-9);
                    shape.AddLine(8,-9,6,-2);
                    shape.AddBezier(6,-2,6,-8,3,-14,-2,-17);
                }
                else if(slot==2)
                {
                    shape.AddPolygon(new[]{new PointF(0,-16),new PointF(12,-16),new PointF(3,-3),
                        new PointF(13,-3),new PointF(-6,17),new PointF(-2,4),new PointF(-12,4)});
                }
                else if(slot==1)
                {
                    for(int j=0;j<6;j++)
                    {
                        float a=j*Tau/6;
                        PointF point=new PointF(Sin(a),Cos(a));
                        shape.StartFigure();shape.AddLine(0,0,point.X*16,point.Y*16);
                        for(int side=-1;side<=1;side+=2)
                        {
                            shape.StartFigure();
                            shape.AddLine(point.X*8,point.Y*8,point.X*12+side*point.Y*5,point.Y*12-side*point.X*5);
                        }
                    }
                }
                else
                {
                    for(int j=0;j<2;j++)
                    {
                        float left=-15+j*13;
                        shape.AddPolygon(new[]{new PointF(left,-11),new PointF(left+7,-11),
                            new PointF(left+16,0),new PointF(left+7,11),new PointF(left,11),new PointF(left+8,0)});
                    }
                }
                int top=slot==0?0xffdf75:slot==2?0xfff5c1:slot==1?0xe3ffff:0xe1ffcd;
                int bottom=slot==0?0xf25329:slot==2?0x9c60ff:slot==1?0x45c4ff:0x48ce94;
                using(var fill=new LinearGradientBrush(new PointF(0,-16),new PointF(0,16),
                    DrawingColor(ready?top:0xcccccc),DrawingColor(ready?bottom:0x707070)))
                {
                    if(slot==1)
                    {
                        edge.Width=5.2f;edge.StartCap=edge.EndCap=LineCap.Round;
                        g.DrawPath(edge,shape);
                        using(var crystal=new Pen(fill,2.8f))g.DrawPath(crystal,shape);
                        Circle(g,0,0,3,0xffffff);
                    }
                    else
                    {
                        g.DrawPath(edge,shape);g.FillPath(fill,shape);
                        if(slot==0)
                        {
                            using(var core=new GraphicsPath())
                            {
                                core.AddBezier(1,-3,-1,3,-8,6,-4,11);
                                core.AddBezier(-4,11,5,17,9,6,1,-3);
                                g.FillPath(ready?Brushes.LightYellow:Brushes.LightGray,core);
                            }
                        }
                    }
                }
            }
            g.Restore(state);
        }
        void CardMap(Graphics g,float cx,float cz,Expedition e)
        {
            const float factor=62.5f/Town.Edge;
            float left=cx-66.5f,top=cz-66;
            using(var shadow=new Pen(DrawingColor(Ink,155),3))
            using(var rim=new Pen(DrawingColor(Cream,230),1))
            {
                g.DrawEllipse(shadow,cx-91,cz-91,182,182);
                g.DrawEllipse(rim,cx-91,cz-91,182,182);
                for(int i=0;i<48;i++)
                {
                    float a=i*Tau/48,dx=Cos(a),dz=Sin(a),r=i%12==0?82:i%3==0?86:89;
                    g.DrawLine(shadow,cx+dx*r,cz+dz*r,cx+dx*91,cz+dz*91);
                    g.DrawLine(rim,cx+dx*r,cz+dz*r,cx+dx*91,cz+dz*91);
                }
            }
            Center(g,"N",mono,Gold,cx,cz-102,24,20);
            Rect(g,cx-3.5f,top+4,7,124,0x627777); Rect(g,left+5,cz-4,123,8,0x627777);
            Rect(g,cx+Town.OrchardLeft*factor,cz-42.2f*factor,Town.OrchardWidth*factor,12.4f*factor,0x98a976);
            for(int i=0;i<5;i++)Circle(g,cx+(Town.FirstTree+i*2.82f)*factor,cz-36*factor,1.1f,0xc3cc9b);
            using(var water=new SolidBrush(DrawingColor(0x93bfc1)))
                g.FillEllipse(water,cx+27.9f*factor,cz+13.6f*factor,8.2f*factor,6.4f*factor);
            using(var border=new Pen(DrawingColor(Ink,185),1))
            foreach(var house in Town.MapBuildings)
            {
                float x=cx+(house.X-house.W/2)*factor,y=cz+(house.Z-house.D/2)*factor;
                Rect(g,x,y,house.W*factor,house.D*factor,0xe3d1ac);
                g.DrawRectangle(border,x,y,house.W*factor,house.D*factor);
            }
            foreach(var cache in e.town.Caches)
                if(!cache.Open)
                {
                    float bx=cx+cache.At.X*factor,bz=cz+cache.At.Z*factor;
                    Rect(g,bx-3,bz-3,6,6,Ink);
                    Rect(g,bx-2.0f,bz-2.0f,4,4,Purple);
                }
            foreach(P p in e.stardust)Star(g,cx+p.X*factor,cz+p.Z*factor,4.3f,Gold);
            using(var gate=new Pen(DrawingColor(e.shards>=3?Mint:0xd9c8df),2))g.DrawEllipse(gate,cx+Town.Exit.X*factor-7,cz+Town.Exit.Z*factor-7,14,14);
            Star(g,cx+Town.Exit.X*factor,cz+Town.Exit.Z*factor,6,e.shards>=3?Mint:0xd9c8df);
            float px=cx+e.player.X*factor,pz=cz+e.player.Z*factor;
            Circle(g,px,pz,6,Ink);Circle(g,px,pz,4,0x77ffdb);Circle(g,px,pz,2,0xffffff);
        }
        void Modal(Graphics g,float w,float h,Expedition e)
        {
            float x=w/2,y=h/2;
            Star(g,x,y-128,14,e.dead?Purple:Gold);
            string heading=e.won?"撤离成功":e.dead?"星灯熄灭了":"行动暂停";
            Center(g,heading,title,Cream,x,y-76,440,58);
            string main=e.won?"你把星屑带回了家。":e.dead?"这一趟没能抵达星门。":"苔铃镇在等你。";
            Center(g,main,body,e.dead?Purple:Mint,x,y-22,430,34);
            string detail=e.won?"本次用时  "+TimeSpan.FromSeconds(e.elapsed).ToString(@"m\:ss")+"     ·     星屑  "+e.shards+" 枚":
                "";
            Center(g,detail,body,Cream,x,y+35,430,34);
            Center(g,"本局金币  "+e.goldCount,label,Gold,x,y+69,430,30);
            string btn=e.pause?(e.usingPad?"A 继续    Y 重新开始":"Enter 继续    R 重新开始    Q 退出"):
                (e.usingPad?"A 再玩一局":"Enter 再玩一局    Q 退出");
            Center(g,btn,label,Gold,x,y+107,374,41);
        }
        static System.Drawing.Color DrawingColor(int c,int a=255){return System.Drawing.Color.FromArgb(a,c>>16&255,c>>8&255,c&255);}
        static GraphicsPath Path(float x,float y,float w,float h,float r)
        {
            GraphicsPath p=new GraphicsPath(); float d=r*2;
            if(r<=0||w<d||h<d){p.AddRectangle(new RectangleF(x,y,w,h));return p;}
            p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);
            p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);p.CloseFigure();return p;
        }
        static void Round(Graphics g,float x,float y,float w,float h,int c,int a,float r)
        { using(var p=Path(x,y,w,h,r))using(var b=new SolidBrush(DrawingColor(c,a)))g.FillPath(b,p); }
        static void Rect(Graphics g,float x,float y,float w,float h,int c)
        {using(var b=new SolidBrush(DrawingColor(c)))g.FillRectangle(b,x,y,w,h);}
        static void Circle(Graphics g,float x,float y,float r,int c)
        {using(var b=new SolidBrush(DrawingColor(c)))g.FillEllipse(b,x-r,y-r,r*2,r*2);}
        static void Star(Graphics g,float x,float y,float r,int c)
        {
            var points=new PointF[8];
            for(int i=0;i<8;i++){float a=(i-2)*Tau/8,k=i%2==0?r:r*.31f;points[i]=new PointF(x+Cos(a)*k,y+Sin(a)*k);}
            using(var edge=new Pen(DrawingColor(Ink),r<5?2:3)){edge.LineJoin=LineJoin.Round;g.DrawPolygon(edge,points);}
            using(var b=new SolidBrush(DrawingColor(c)))g.FillPolygon(b,points);
        }
        static void Heart(Graphics g,float x,float y,float r,int c)
        {
            using(var p=new GraphicsPath())using(var b=new SolidBrush(DrawingColor(c)))
            {
                p.AddBezier(x,y+r,x-1.4f*r,y+.15f*r,x-1.29f*r,y-1.14f*r,x,y-.50f*r);
                p.AddBezier(x,y-.50f*r,x+1.29f*r,y-1.14f*r,x+1.4f*r,y+.15f*r,x,y+r);
                using(var edge=new Pen(DrawingColor(Ink),3))g.DrawPath(edge,p);
                g.FillPath(b,p);
            }
        }
        void Text(Graphics g,string s,Font f,int c,float x,float y)
        {Outlined(g,s,f,c,new RectangleF(x,y,500,64),leftAligned);}
        void Center(Graphics g,string s,Font f,int c,float x,float y,float w,float h)
        {Outlined(g,s,f,c,new RectangleF(x-w/2,y-h/2,w,h),middle);}
        readonly StringFormat leftAligned=StringFormat.GenericTypographic;
        float pixelScale;
        sealed class Caption
        {
            internal Bitmap Image;
            internal int X,Y;
        }
        readonly Dictionary<Tuple<string,Font,int,SizeF,bool>,Caption> captions=new Dictionary<Tuple<string,Font,int,SizeF,bool>,Caption>();
        readonly Queue<Tuple<string,Font,int,SizeF,bool>> order=new Queue<Tuple<string,Font,int,SizeF,bool>>();
        void ClearLabels()
        {
            foreach(var item in captions.Values)item.Image.Dispose();
            captions.Clear();order.Clear();
        }
        void Outlined(Graphics g,string s,Font f,int c,RectangleF rect,StringFormat format)
        {
            if(String.IsNullOrEmpty(s))return;
            var key=Tuple.Create(s,f,c,rect.Size,format==middle);
            Caption item;
            if(!captions.TryGetValue(key,out item))
            {
                using(var outline=new GraphicsPath())
                using(var edge=new Pen(DrawingColor(0x192732,226),f.Size>=20?4:2.8f))
                using(var fill=new SolidBrush(DrawingColor(c)))
                using(var shadow=new Pen(DrawingColor(0x10131e,95),edge.Width+1))
                {
                    edge.LineJoin=shadow.LineJoin=LineJoin.Round;
                    outline.AddString(s,f.FontFamily,(int)f.Style,f.Size,new RectangleF(PointF.Empty,rect.Size),format);
                    RectangleF bounds=outline.GetBounds();
                    bounds.Inflate(5,6);
                    item=new Caption{X=(int)Math.Floor(bounds.X*pixelScale),Y=(int)Math.Floor(bounds.Y*pixelScale)};
                    item.Image=new Bitmap((int)Math.Ceiling(bounds.Width*pixelScale)+1,(int)Math.Ceiling(bounds.Height*pixelScale)+1,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                    using(var canvas=Graphics.FromImage(item.Image))
                    {
                        canvas.SmoothingMode=SmoothingMode.AntiAlias;
                        canvas.TranslateTransform(-item.X,-item.Y);
                        canvas.ScaleTransform(pixelScale,pixelScale);
                        canvas.TranslateTransform(0,1.5f);
                        canvas.DrawPath(shadow,outline);
                        canvas.TranslateTransform(0,-1.5f);
                        canvas.DrawPath(edge,outline);canvas.FillPath(fill,outline);
                    }
                }
                if(order.Count>=128)
                {
                    var old=order.Dequeue();
                    captions[old].Image.Dispose();captions.Remove(old);
                }
                captions.Add(key,item);order.Enqueue(key);
            }
            var saved=g.Save();
            g.ResetTransform();
            g.DrawImageUnscaled(item.Image,(int)Math.Round(rect.X*pixelScale)+item.X,(int)Math.Round(rect.Y*pixelScale)+item.Y);
            g.Restore(saved);
        }
        public void Dispose(){ClearLabels();leftAligned.Dispose();small.Dispose();body.Dispose();label.Dispose();title.Dispose();mono.Dispose();middle.Dispose();}
    }
}




