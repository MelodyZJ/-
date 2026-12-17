using System;
using System.Drawing;
using System.Collections.Generic;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.IO;

internal class G
{
    const string GL = "opengl32.dll";
    [StructLayout(LayoutKind.Sequential)]
    struct PixelFormat
    {
        public ushort size, version;
        public uint flags;
        public byte pixelType, colorBits, redBits, redShift, greenBits, greenShift,
            blueBits, blueShift, alphaBits, alphaShift, accumBits, accumRed, accumGreen,
            accumBlue, accumAlpha, depthBits, stencilBits, auxBuffers, layerType, reserved;
        public uint layerMask, visibleMask, damageMask;
    }
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr window);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr window, IntPtr dc);
    [DllImport("gdi32.dll")] static extern int ChoosePixelFormat(IntPtr dc, ref PixelFormat format);
    [DllImport("gdi32.dll")] static extern bool SetPixelFormat(IntPtr dc, int index, ref PixelFormat format);
    [DllImport("gdi32.dll")] internal static extern bool SwapBuffers(IntPtr dc);
    [DllImport(GL)] static extern IntPtr wglCreateContext(IntPtr dc);
    [DllImport(GL)] static extern bool wglMakeCurrent(IntPtr dc, IntPtr context);
    [DllImport(GL)] static extern bool wglDeleteContext(IntPtr context);
    [DllImport(GL)] internal static extern void glViewport(int x,int y,int w,int h);
    [DllImport(GL)] internal static extern void glClearColor(float r,float g,float b,float a);
    [DllImport(GL)] internal static extern void glClear(uint mask);
    [DllImport(GL)] internal static extern void glEnable(uint item);
    [DllImport(GL)] internal static extern void glDisable(uint item);
    [DllImport(GL)] internal static extern void glDepthMask(byte enabled);
    [DllImport(GL)] internal static extern void glBlendFunc(uint src,uint dst);
    [DllImport(GL)] internal static extern void glMatrixMode(uint mode);
    [DllImport(GL)] internal static extern void glLoadIdentity();
    [DllImport(GL)] internal static extern void glOrtho(double l,double r,double b,double t,double n,double f);
    [DllImport(GL)] internal static extern void glTranslatef(float x,float y,float z);
    [DllImport(GL)] internal static extern void glMultMatrixf(float[] values);
    [DllImport(GL)] internal static extern void glRotatef(float angle,float x,float y,float z);
    [DllImport(GL)] internal static extern void glScalef(float x,float y,float z);
    [DllImport(GL)] internal static extern void glPushMatrix();
    [DllImport(GL)] internal static extern void glPopMatrix();
    [DllImport(GL)] internal static extern void glBegin(uint mode);
    [DllImport(GL)] internal static extern void glEnd();
    [DllImport(GL)] internal static extern void glVertex3f(float x,float y,float z);
    [DllImport(GL)] internal static extern void glColor4f(float r,float g,float b,float a);
    [DllImport(GL)] internal static extern uint glGenLists(int count);
    [DllImport(GL)] internal static extern void glNewList(uint list,uint mode);
    [DllImport(GL)] internal static extern void glEndList();
    [DllImport(GL)] internal static extern void glCallList(uint list);
    [DllImport(GL)] internal static extern void glGenTextures(int n,out uint texture);
    [DllImport(GL)] internal static extern void glBindTexture(uint target,uint texture);
    [DllImport(GL)] internal static extern void glTexParameteri(uint target,uint name,int value);
    [DllImport(GL)] internal static extern void glTexCoord2f(float u,float v);
    [DllImport(GL)] internal static extern void glTexImage2D(uint target,int level,int internalFormat,int w,int h,int border,uint format,uint type,IntPtr data);
    [DllImport(GL)] internal static extern void glTexSubImage2D(uint target,int level,int x,int y,int w,int h,uint format,uint type,IntPtr data);
    [DllImport(GL)] static extern void glReadPixels(int x,int y,int w,int h,uint format,uint type,IntPtr data);
    [DllImport(GL)] internal static extern uint glGetError();

    internal const uint Depth=0x0B71, Blend=0x0BE2, Texture=0x0DE1, Quads=7, Triangles=4, Fan=6;
    internal static IntPtr Dc;
    static IntPtr context;
    [DllImport(GL)] internal static extern void glFinish();
    [DllImport(GL)] static extern IntPtr glGetString(uint field);
    internal static string Renderer {get{return Marshal.PtrToStringAnsi(glGetString(0x1F01))??"Unknown";}}
    // Resolve a 2x scene into the window. Legacy OpenGL drivers use native rendering.
    [DllImport(GL,ExactSpelling=true,CharSet=CharSet.Ansi)] static extern IntPtr wglGetProcAddress(string name);
    delegate void Generate(int count,out uint id);
    delegate void Bind(uint target,uint id);
    delegate void Attach(uint target,uint attachment,uint type,uint id,int level);
    delegate uint Status(uint target);
    delegate void Blit(int x,int y,int w,int h,int x2,int y2,int w2,int h2,uint mask,uint filter);
    static Bind bindFrame;
    static Blit blit;
    static Status checkFrame;
    static uint frame,colorBuffer,depthBuffer;
    static Size allocated;
    const uint Framebuffer=0x8D40;
    static T Extension<T>(string name) where T:class
    {
        var address=wglGetProcAddress(name);
        return address.ToInt64()<=3?null:Marshal.GetDelegateForFunctionPointer(address,typeof(T)) as T;
    }
    static void InitResolution()
    {
        var generate=Extension<Generate>("glGenFramebuffers");
        var attach=Extension<Attach>("glFramebufferTexture2D");
        bindFrame=Extension<Bind>("glBindFramebuffer");
        blit=Extension<Blit>("glBlitFramebuffer");
        checkFrame=Extension<Status>("glCheckFramebufferStatus");
        if(generate==null||attach==null||bindFrame==null||blit==null||checkFrame==null)return;
        generate(1,out frame);
        bindFrame(Framebuffer,frame);
        glGenTextures(1,out colorBuffer);glGenTextures(1,out depthBuffer);
        glBindTexture(Texture,colorBuffer);
        attach(Framebuffer,0x8CE0,Texture,colorBuffer,0);
        glBindTexture(Texture,depthBuffer);
        attach(Framebuffer,0x8D00,Texture,depthBuffer,0);
        bindFrame(Framebuffer,0);
    }
    internal static bool NativeResolution;
    static bool resolving;
    internal static Size BeginScene(Size window)
    {
        resolving=false;
        if(NativeResolution||frame==0||(long)window.Width*window.Height>2400000)return window;
        Size target=new Size(window.Width*2,window.Height*2);
        bindFrame(Framebuffer,frame);
        if(target!=allocated)
        {
            foreach(uint id in new[]{colorBuffer,depthBuffer})
            {
                glBindTexture(Texture,id);
                glTexParameteri(Texture,0x2801,0x2600);
                glTexParameteri(Texture,0x2800,0x2600);
                glTexImage2D(Texture,0,id==colorBuffer?0x8058:0x81A6,target.Width,target.Height,0,
                    id==colorBuffer?0x1908u:0x1902u,0x1405,IntPtr.Zero);
            }
            if(checkFrame(Framebuffer)!=0x8CD5||glGetError()!=0)
            {
                bindFrame(Framebuffer,0);frame=0;return window;
            }
            allocated=target;
        }
        resolving=true;
        return target;
    }
    internal static void ResolveScene(Size window)
    {
        if(!resolving)return;
        bindFrame(0x8CA9,0);
        blit(0,0,allocated.Width,allocated.Height,0,0,window.Width,window.Height,0x4000,0x2601);
        bindFrame(Framebuffer,0);
        glViewport(0,0,window.Width,window.Height);
    }

    internal static void Open(IntPtr window)
    {
        Dc=GetDC(window);
        var f=new PixelFormat {size=(ushort)Marshal.SizeOf(typeof(PixelFormat)),version=1,flags=37,colorBits=32,depthBits=24};
        int index=ChoosePixelFormat(Dc,ref f);
        if(index==0 || !SetPixelFormat(Dc,index,ref f)) throw new InvalidOperationException("无法设置 OpenGL 像素格式。");
        context=wglCreateContext(Dc);
        if(context==IntPtr.Zero || !wglMakeCurrent(Dc,context)) throw new InvalidOperationException("无法建立 OpenGL 上下文。");
        InitResolution();
        glBlendFunc(0x0302,0x0303);
    }
    internal static void Close(IntPtr window)
    {
        orbMeshes.Clear();cacheOrbs=false;
        if(context!=IntPtr.Zero) { wglMakeCurrent(IntPtr.Zero,IntPtr.Zero); wglDeleteContext(context); }
        if(Dc!=IntPtr.Zero) ReleaseDC(window,Dc);
    }
    internal static void Projection(double x,double y,double near,double far)
    {
        glMatrixMode(0x1701); glLoadIdentity(); glOrtho(-x,x,-y,y,near,far);
        glMatrixMode(0x1700); glLoadIdentity();
    }
    internal static void Upload(Bitmap bitmap, bool allocate,int band)
    {
        var bits=bitmap.LockBits(new Rectangle(0,0,bitmap.Width,bitmap.Height),ImageLockMode.ReadOnly,PixelFormatAlias);
        try
        {
            if(allocate) glTexImage2D(Texture,0,4,bitmap.Width,bitmap.Height,0,0x80E1,0x1401,bits.Scan0);
            else if(band>0&&band*2<bitmap.Height&&bits.Stride==bitmap.Width*4)
            {
                int bottom=bitmap.Height-band;
                glTexSubImage2D(Texture,0,0,0,bitmap.Width,band,0x80E1,0x1401,bits.Scan0);
                glTexSubImage2D(Texture,0,0,bottom,bitmap.Width,band,0x80E1,0x1401,IntPtr.Add(bits.Scan0,bottom*bits.Stride));
            }
            else glTexSubImage2D(Texture,0,0,0,bitmap.Width,bitmap.Height,0x80E1,0x1401,bits.Scan0);
        }
        finally { bitmap.UnlockBits(bits); }
    }
    const System.Drawing.Imaging.PixelFormat PixelFormatAlias=System.Drawing.Imaging.PixelFormat.Format32bppArgb;
    internal static void Screenshot(int w,int h,string path)
    {
        using(var image=new Bitmap(w,h,PixelFormatAlias))
        {
            var bits=image.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,PixelFormatAlias);
            glReadPixels(0,0,w,h,0x80E1,0x1401,bits.Scan0);
            var row=new byte[w*4];
            for(int y=0;y<h;y++)
            {
                var address=IntPtr.Add(bits.Scan0,y*bits.Stride);
                Marshal.Copy(address,row,0,row.Length);
                for(int i=3;i<row.Length;i+=4) row[i]=255;
                Marshal.Copy(row,0,address,row.Length);
            }
            image.UnlockBits(bits);
            image.RotateFlip(RotateFlipType.RotateNoneFlipY);
            image.Save(path,ImageFormat.Png);
        }
    }

    internal static float Sin(float a) {return (float)Math.Sin(a);}
    internal static float Cos(float a) {return (float)Math.Cos(a);}
    internal const float Tau=6.2831853f;
    internal static void Color(int c,float light=1,float alpha=1)
    {
        float warmth=Math.Max(-.42f,Math.Min(.35f,light-.93f));
        glColor4f(Math.Min(1,((c>>16)&255)*(light+warmth*.45f)/255f),
            Math.Min(1,((c>>8)&255)*(light+warmth*.11f)/255f),
            Math.Min(1,(c&255)*(light-warmth*.34f)/255f),alpha);
    }
    internal static void V(float x,float y,float z) {glVertex3f(x,y,z);}
    internal static void Quad(float x0,float y0,float z0,float x1,float y1,float z1,float x2,float y2,float z2,float x3,float y3,float z3)
    { V(x0,y0,z0); V(x1,y1,z1); V(x2,y2,z2); V(x3,y3,z3); }
    [DllImport(GL,EntryPoint="glTexImage2D")]
    static extern void UploadTile(uint target,int level,int format,int width,int height,int border,uint source,uint type,byte[] pixels);

    internal static uint CreateTileTexture()
    {
        uint texture;
        glGenTextures(1,out texture);
        glBindTexture(Texture,texture);
        glTexParameteri(Texture,0x2801,0x2703); // Linear sampling between mip levels.
        glTexParameteri(Texture,0x2800,0x2601);
        glTexParameteri(Texture,0x2802,0x812F);
        glTexParameteri(Texture,0x2803,0x812F);
        int size=32;
        byte[] pixels=new byte[size*size*4];
        for(int y=0;y<size;y++)
        for(int x=0;x<size;x++)
        {
            int edge=Math.Min(Math.Min(x,y),size-1-Math.Max(x,y));
            byte shade=(byte)(edge==0?218:edge==1?249:255);
            int index=(y*size+x)*4;
            pixels[index]=pixels[index+1]=pixels[index+2]=shade;
            pixels[index+3]=255;
        }
        for(int level=0;;level++)
        {
            UploadTile(Texture,level,4,size,size,0,0x1908,0x1401,pixels);
            if(size==1)break;
            int half=size/2;
            byte[] smaller=new byte[half*half*4];
            for(int y=0;y<half;y++)
            for(int x=0;x<half;x++)
            for(int c=0;c<4;c++)
            {
                int i=(y*size+x)*8+c;
                smaller[(y*half+x)*4+c]=(byte)((pixels[i]+pixels[i+4]+pixels[i+size*4]+pixels[i+size*4+4]+2)/4);
            }
            size=half;pixels=smaller;
        }
        return texture;
    }

    internal static void Ground(float x,float z,float w,float d,int c,float y=.01f)
    {
        Color(c); glBegin(Quads); Quad(x-w/2,y,z-d/2,x+w/2,y,z-d/2,x+w/2,y,z+d/2,x-w/2,y,z+d/2); glEnd();
    }
    internal static void Box(float x,float y,float z,float w,float h,float d,int c)
    {
        float l=x-w/2,r=x+w/2,n=z-d/2,f=z+d/2,t=y+h;
        glBegin(Quads);
        Color(c,1.13f); Quad(l,t,n,r,t,n,r,t,f,l,t,f);
        Color(c,.84f); Quad(l,y,f,r,y,f,r,t,f,l,t,f);
        Color(c,.72f); Quad(l,y,n,r,y,n,r,t,n,l,t,n);
        Color(c,1.09f); Quad(l,y,n,l,y,f,l,t,f,l,t,n);
        Color(c,.78f); Quad(r,y,n,r,y,f,r,t,f,r,t,n);
        glEnd();
    }
    internal static void Disc(float x,float y,float z,float rx,float rz,int c,float alpha=1,int steps=24)
    {
        Color(c,1,alpha); glBegin(Fan); V(x,y,z);
        for(int i=0;i<=steps;i++){float a=Tau*i/steps; V(x+Cos(a)*rx,y,z+Sin(a)*rz);}
        glEnd();
    }
    internal static void Ring(float x,float y,float z,float radius,float width,int c,float alpha=1,int steps=36)
    {
        Color(c,1,alpha); glBegin(Quads);
        for(int i=0;i<steps;i++)
        {
            float a=Tau*i/steps,b=Tau*(i+1)/steps,r=radius-width;
            Quad(x+Cos(a)*r,y,z+Sin(a)*r,x+Cos(a)*radius,y,z+Sin(a)*radius,
                x+Cos(b)*radius,y,z+Sin(b)*radius,x+Cos(b)*r,y,z+Sin(b)*r);
        }
        glEnd();
    }
    internal static void Shadow(float x,float z,float rx,float rz,float y=.076f,float height=.65f)
    {
        float dx=height*.56f,dz=height*.41f;
        SoftDisc(x+dx*.62f,y,z+dz*.63f,rx+dx*.62f,rz+dz*.56f,.28f);
        SoftDisc(x+.055f,y+.001f,z+.071f,rx*.91f,rz*.88f,.41f);
    }
    internal static void SoftDisc(float x,float y,float z,float rx,float rz,float alpha)
    {
        const int steps=24, tint=0x26364d;
        glEnable(Blend);glDepthMask(0);
        Color(tint,1,alpha);glBegin(Fan);V(x,y,z);
        for(int i=0;i<=steps;i++){float t=Tau*i/steps;V(x+Cos(t)*rx*.68f,y,z+Sin(t)*rz*.68f);}
        glEnd();glBegin(Quads);
        for(int i=0;i<steps;i++)
        {
            float a=Tau*i/steps,b=Tau*(i+1)/steps;
            Color(tint,1,alpha); V(x+Cos(a)*rx*.68f,y,z+Sin(a)*rz*.68f);V(x+Cos(b)*rx*.68f,y,z+Sin(b)*rz*.68f);
            Color(tint,1,0);V(x+Cos(b)*rx,y,z+Sin(b)*rz);V(x+Cos(a)*rx,y,z+Sin(a)*rz);
        }
        glEnd();glDepthMask(1);glDisable(Blend);
    }
    internal static void BuildingShadow(float x,float z,float w,float d,float height)
    {
        float dx=height*.68f,dz=height*.52f;
        float l=x-w/2,r=x+w/2,n=z-d/2,f=z+d/2,y=.078f;
        float[] xs={l,r,r+dx,r+dx,l+dx,l};
        float[] zs={n,n,n+dz,f+dz,f+dz,f};
        float cx=x+dx*.5f,cz=z+dz*.5f;
        glEnable(Blend);glDepthMask(0);
        Color(0x324461,1,.44f);glBegin(Fan); V(cx,y,cz);
        for(int i=0;i<=6;i++)V(xs[i%6],y,zs[i%6]);
        glEnd();glBegin(Quads);
        for(int i=0;i<6;i++)
        {
            int j=(i+1)%6;
            Color(0x324461,1,.44f);V(xs[i],y,zs[i]);V(xs[j],y,zs[j]);
            Color(0x324461,1,0);V(cx+(xs[j]-cx)*1.13f,y,cz+(zs[j]-cz)*1.13f);
            V(cx+(xs[i]-cx)*1.13f,y,cz+(zs[i]-cz)*1.13f);
        }
        glEnd();glDepthMask(1);glDisable(Blend);
    }
    internal static void Frustum(float x,float y,float z,float r1,float r2,float h,int c,int steps=12,float shift=0)
    {
        glBegin(Quads);
        for(int i=0;i<steps;i++)
        {
            float a=Tau*i/steps,b=Tau*(i+1)/steps;
            Color(c,.91f+.25f*Cos((a+b)/2+2.56f));
            Quad(x+Cos(a)*r1,y,z+Sin(a)*r1,x+Cos(b)*r1,y,z+Sin(b)*r1,
                x+shift+Cos(b)*r2,y+h,z+Sin(b)*r2,x+shift+Cos(a)*r2,y+h,z+Sin(a)*r2);
        }
        glEnd(); if(r2>0) Disc(x+shift,y+h,z,r2,r2,c,1,steps);
    }
    static readonly Dictionary<long,uint> orbMeshes=new Dictionary<long,uint>();
    internal static bool cacheOrbs;
    internal static void Orb(float x,float y,float z,float rx,float ry,float rz,int c,int slices=12,int stacks=7)
    {
        // Static scenery already has its own display lists. Only cache dynamic meshes.
        if(cacheOrbs)
        {
            long key=((long)c<<16)|(uint)(slices<<8|stacks);
            uint mesh;
            if(!orbMeshes.TryGetValue(key,out mesh)&&orbMeshes.Count<512)
            {
                mesh=glGenLists(1);
                if(mesh!=0)
                {
                    glNewList(mesh,0x1300);
                    DrawOrb(0,0,0,1,1,1,c,slices,stacks);
                    glEndList();
                    orbMeshes.Add(key,mesh);
                }
            }
            if(mesh!=0)
            {
                glPushMatrix();glTranslatef(x,y,z);glScalef(rx,ry,rz);
                glCallList(mesh);glPopMatrix();
                return;
            }
        }
        DrawOrb(x,y,z,rx,ry,rz,c,slices,stacks);
    }
    static void DrawOrb(float x,float y,float z,float rx,float ry,float rz,int c,int slices,int stacks)
    {
        glBegin(Quads);
        for(int j=0;j<stacks;j++)
        {
            float lo=Tau*(j/(float)stacks-.5f)/2,hi=Tau*((j+1)/(float)stacks-.5f)/2;
            float yl=y+ry*Sin(lo),yh=y+ry*Sin(hi),rl=Cos(lo),rh=Cos(hi);
            for(int i=0;i<slices;i++)
            {
                float a=Tau*i/slices,b=Tau*(i+1)/slices, ca=Cos(a),cb=Cos(b),sa=Sin(a),sb=Sin(b);
                float light=.92f+.28f*Sin((lo+hi)/2)+.29f*Cos((a+b)/2+2.56f)*((rl+rh)*.5f);
                Color(c,light);
                Quad(x+rx*ca*rl,yl,z+rz*sa*rl,x+rx*cb*rl,yl,z+rz*sb*rl,
                    x+rx*cb*rh,yh,z+rz*sb*rh,x+rx*ca*rh,yh,z+rz*sa*rh);
            }
        }
        glEnd();
    }
}


