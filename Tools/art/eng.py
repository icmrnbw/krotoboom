import numpy as np, cv2, math
def H(h): h=h.lstrip('#'); return np.array([int(h[i:i+2],16)/255 for i in (0,2,4)],np.float32)
def fbm(h,w,cell,seed,oct=4,ax=1.0):
    r=np.random.default_rng(seed); o=np.zeros((h,w),np.float32); a=1.0; t=0
    for k in range(oct):
        c=max(2,cell/2**k); g=r.random((int(h/c)+3,int(w/(c*ax))+3),np.float32)
        o+=a*cv2.resize(g,(w,h),interpolation=cv2.INTER_CUBIC); t+=a; a*=.55
    o/=t; m,s=o.mean(),o.std(); return np.clip(.5+(o-m)/(s*4.5),0,1)
def smooth(p,n=8):
    p=np.array(p,float); N=len(p); out=[]
    for i in range(N):
        a,b,c,d=p[(i-1)%N],p[i],p[(i+1)%N],p[(i+2)%N]
        for k in range(n):
            t=k/n; out.append(.5*((2*b)+(-a+c)*t+(2*a-5*b+4*c-d)*t*t+(-a+3*b-3*c+d)*t**3))
    return np.array(out)
def P(*p): return ('p',np.array(p,float))
def SM(*p): return ('p',smooth(p))
def EL(cx,cy,rx,ry,rot=0):
    t=np.linspace(0,2*np.pi,40,endpoint=False); c,s=math.cos(math.radians(rot)),math.sin(math.radians(rot))
    x,y=rx*np.cos(t),ry*np.sin(t); return ('p',np.stack([cx+x*c-y*s,cy+x*s+y*c],1))
def LN(w,*p): return ('l',np.array(p,float),w)
STY={
 'diesel':dict(ink=H('#1c1510'),ow=1.15,oa=.9),
 'comic':dict(ink=H('#0d0b0c'),ow=2.1,oa=1.0),
 'sunset':dict(ink=H('#150d10'),ow=1.0,oa=.85),
}
class Cv:
    def __init__(s,W,Hh,S,style,sun=(600,215)):
        s.W,s.H,s.S,s.style,s.sun=W,Hh,S,style,sun
        s.w,s.h=int(W*S),int(Hh*S); s.im=np.zeros((s.h,s.w,3),np.float32); s.T=(0,0,1,1)
        s.n=fbm(s.h,s.w,26*S,1,6); s.f=fbm(s.h,s.w,3.2*S,2,3); s.k=STY[style]; s.occ=np.zeros((s.h,s.w),np.float32)
        yy,xx=np.mgrid[0:s.h,0:s.w].astype(np.float32); a=3.3*S
        u=(xx+yy)*.7071/a; v=(xx-yy)*.7071/a
        s.dot=np.hypot(u-np.floor(u)-.5,v-np.floor(v)-.5)/.7071; del xx,yy
    def tr(s,p):
        ox,oy,k,f=s.T; q=np.empty_like(p); q[:,0]=(ox+p[:,0]*k*f)*s.S; q[:,1]=(s.H-(oy+p[:,1]*k))*s.S; return q
    def mask(s,shapes,m):
        if not isinstance(shapes,list): shapes=[shapes]
        q=[(x[0],s.tr(x[1]),x[2] if len(x)>2 else 0) for x in shapes]
        a=np.concatenate([z[1] for z in q]); g=m+max([z[2] for z in q])*s.T[2]*s.S+3
        x0,y0=np.floor(a.min(0)-g).astype(int); x1,y1=np.ceil(a.max(0)+g).astype(int)
        x0,y0=max(0,x0),max(0,y0); x1,y1=min(s.w,x1),min(s.h,y1)
        if x1-x0<2 or y1-y0<2: return None
        M=np.zeros((y1-y0,x1-x0),np.uint8)
        for t,pt,w in q:
            i=np.round((pt-[x0,y0])*16).astype(np.int32)
            if t=='p': cv2.fillPoly(M,[i],255,cv2.LINE_AA,4)
            else: cv2.polylines(M,[i],False,255,max(1,int(round(w*s.T[2]*s.S))),cv2.LINE_AA,4)
        return x0,y0,x1,y1,M.astype(np.float32)/255
    def part(s,shapes,col,infl=5,tex=.5,ink=True,rust=None,bump=1.0,ow=None,emit=False,shadow=True):
        if isinstance(col,str): col=H(col)
        S=s.S; k=s.k; o=(ow if ow is not None else k['ow'])*S; ig=max(1.2,infl*s.T[2]*S*.55)
        r=s.mask(shapes,ig*1.5+o+2)
        if r is None: return
        x0,y0,x1,y1,M=r; sl=(slice(y0,y1),slice(x0,x1)); dst=s.im[sl]; n=s.n[sl]; f=s.f[sl]
        if ink:
            d=cv2.distanceTransform((M<.5).astype(np.uint8),cv2.DIST_L2,5)
            wo=o*(.45+1.2*n) if s.style=='comic' else o
            a=np.clip(wo-d+.5,0,1)*k['oa']; a=a[...,None]; dst[:]=dst*(1-a)+k['ink']*a
        if emit:
            dst[:]=dst*(1-M[...,None])+col*M[...,None]; return
        hb=cv2.GaussianBlur(M,(0,0),ig); gx=cv2.Sobel(hb,cv2.CV_32F,1,0,ksize=3)/8*ig*2.5; gy=cv2.Sobel(hb,cv2.CV_32F,0,1,ksize=3)/8*ig*2.5
        lit=.5*gx+.85*gy              # light from the upper left (normal points down the height field)
        c=np.broadcast_to(col,M.shape+(3,)).copy()
        if rust is not None:
            t=np.clip((n-.5)*5+.25,0,1)[...,None]*.85; c=c*(1-t)+(H(rust) if isinstance(rust,str) else rust)*t
        if s.style=='comic':
            v=.62+lit*1.5*bump+(n-.5)*.35*tex+(f-.5)*.30*tex
            c=c*np.where(v>.95,1.13,1.0)[...,None]
            mid=np.clip((v-.36)/.24,0,1); dots=np.clip((s.dot[sl]-(1-mid)*1.0)*S*1.2+.5,0,1)   # halftone into shadow
            dots=np.where(v>.60,1,np.where(v<.36,0,dots))
            c=c*dots[...,None]+k['ink']*(1-dots[...,None])
        else:
            g=1+tex*((n-.5)*.75+(f-.5)*.45)
            if s.style=='sunset':
                sx,sy=(s.sun[0]*S-(x0+x1)/2),((s.H-s.sun[1])*S-(y0+y1)/2); L=math.hypot(sx,sy)+1; sx/=L; sy/=L
                v=np.clip(.50+lit*.45*bump,.14,1.1)*g; c=c*v[...,None]*np.array([.80,.66,.72],np.float32)
                edge=np.clip(1-hb,0,1); rim=np.clip(-(gx*sx+gy*sy)-.10,0,1)*edge
                c+= (rim*2.6)[...,None]*np.array([1.0,.55,.20],np.float32)*(.35+.65*np.clip(1.25-L/(620*S),0,1))
            else:
                v=np.clip(.80+lit*.95*bump,.25,1.5)*g; c=c*v[...,None]*np.array([1.02,1.0,.96],np.float32)
        a=M[...,None]; dst[:]=dst*(1-a)+np.clip(c,0,1.2)*a
    def flat(s,shapes,col,a=1.0,blur=0):
        if isinstance(col,str): col=H(col)
        r=s.mask(shapes,blur*s.S*3+2)
        if r is None: return
        x0,y0,x1,y1,M=r
        if blur: M=cv2.GaussianBlur(M,(0,0),blur*s.S)
        d=s.im[y0:y1,x0:x1]; M=(M*a)[...,None]; d[:]=d*(1-M)+col*M
    def glow(s,cx,cy,r,col,a=1.0):
        ox,oy,k,f=s.T; X=(ox+cx*k*f)*s.S; Y=(s.H-(oy+cy*k))*s.S; R=r*s.S
        x0,x1=int(max(0,X-R)),int(min(s.w,X+R)); y0,y1=int(max(0,Y-R)),int(min(s.h,Y+R))
        if x1<=x0 or y1<=y0: return
        yy,xx=np.mgrid[y0:y1,x0:x1].astype(np.float32); q=np.clip(1-np.hypot(xx-X,yy-Y)/R,0,1)**2*a
        d=s.im[y0:y1,x0:x1]; d[:]=1-(1-np.clip(d,0,1))*(1-q[...,None]*(H(col) if isinstance(col,str) else col))
    def out(s,scale=.5):
        b=(np.clip(s.im,0,1)*255).astype(np.uint8); b=cv2.resize(b,None,fx=scale,fy=scale,interpolation=cv2.INTER_AREA)
        return b
