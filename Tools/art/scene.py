import sys,random,numpy as np
from eng import *
from mole import mole
from PIL import Image,ImageDraw,ImageFont
st=sys.argv[1]; out=sys.argv[2]; S=4; W,Ht=1200,540
C={
 'diesel':dict(sky=('#6f6a58','#b3a583','#d2bd8c'),far='#9a8d70',mid='#7a6d55',near='#574b3b',dirt='#5b4632',grass='#5f5a35',conc='#8a8371',brick='#7d4a35',wood='#6e4c30',steel='#6a665b',sand='#9a8760',water='#4b4a3a',smoke='#3a332b',dust='#c9b58a'),
 'comic':dict(sky=('#7e2a22','#c9563a','#ecd9ae'),far='#a8432f',mid='#5c1f1c',near='#1d1415',dirt='#6b5a49',grass='#6b5a49',conc='#d8cbb0',brick='#b2503a',wood='#a8835c',steel='#a39d92',sand='#d4c193',water='#1d1718',smoke='#0f0c0d',dust='#ecd9ae'),
 'sunset':dict(sky=('#3a2b44','#a8503f','#f6a850'),far='#b8694b',mid='#7f4640',near='#4c2d33',dirt='#4c372c',grass='#4d4530',conc='#857a6c',brick='#7d4a38',wood='#6e4a30',steel='#67615c',sand='#8d7850',water='#3f2a34',smoke='#2b1e25',dust='#f0a35c'),
}[st]
SUN=(600,205); cv=Cv(W,Ht,S,st,sun=SUN); rnd=random.Random(5)
# sky
t=np.linspace(0,1,cv.h)[:,None]; a,b,c=[H(q) for q in C['sky']]
g=np.where(t<.45,a+(b-a)*(t/.45),b+(c-b)*np.clip((t-.45)/.3,0,1)).astype(np.float32); cv.im[:]=g[:,None,:]
if st=='comic':
    cv.im[:]=H('#c9563a')                                   # flat ink sky: red field, halftone, black cloud masses
    q=np.clip((t*1.15+.02),0,1); dots=np.clip((cv.dot-(1-q))*4+.5,0,1)[...,None]; cv.im[:]=H('#c9563a')*dots+H('#7a221c')*(1-dots)
    cv.flat(EL(SUN[0],SUN[1]+55,120,120),'#ecd9ae',1)
else:
    n=cv2.resize(fbm(cv.h//4,cv.w//4,60*S/4,9,5,3.0),(cv.w,cv.h)); m=np.clip((n-.5)*3,0,1)*np.clip(1.15-t*1.3,0,1)
    cv.im[:]=cv.im*(1-m[...,None]*.6)+(a*.72)*(m[...,None]*.6)
    if st=='sunset':
        cv.glow(*SUN,560,'#ff8a3c',.75); cv.glow(*SUN,230,'#ffd27a',.9); cv.flat(EL(*SUN,46,46),'#fff0c0',1,blur=2)
    else: cv.glow(640,230,420,'#e6d29a',.45)
def smoke(x,y,w,h,col,al,seed,lean=40,n=60):
    r=random.Random(seed)
    if st=='comic':
        for i in range(16):
            k=i/15; cv.flat(EL(x+lean*k**1.4+r.uniform(-1,1)*w*.2,y+h*k,w*(.35+.75*k)*r.uniform(.8,1.1),w*(.35+.6*k)),col,1)
    else:
        for i in range(n):
            k=r.random(); cv.flat(EL(x+lean*k**1.4+r.uniform(-1,1)*w*(.2+.5*k),y+h*k,w*(.25+.55*k),w*(.22+.5*k)),col,al*(1-k*.75),blur=w*.12)
def ruins(base,col,seed,hs,al=1,step=(24,60)):
    r=random.Random(seed); x=-20
    while x<W+20:
        w=r.uniform(*step); h=r.uniform(*hs); top=[(x,base-80),(x,base+h)]
        k=6
        for i in range(1,k): top.append((x+w*i/k,base+h*r.uniform(.72,1.05)))
        top+=[(x+w,base+h*r.uniform(.5,.9)),(x+w,base-80)]; cv.flat(P(*top),col,al)
        if r.random()<.35: cv.flat(P((x+w*.4,base+h*.7),(x+w*.42,base+h*1.75),(x+w*.6,base+h*1.75),(x+w*.64,base+h*.7)),col,al)
        for i in range(int(w//11)):
            for j in range(int(h*.6//13)):
                if r.random()<.55: cv.flat(P((x+5+i*11,base+6+j*13),(x+10+i*11,base+6+j*13),(x+10+i*11,base+13+j*13),(x+5+i*11,base+13+j*13)),C['sky'][2] if st!='comic' else '#c9563a',al*.55)
        x+=w*r.uniform(.8,1.5)
def haze(y0,y1,col,a):
    yy=np.linspace(Ht,0,cv.h)[:,None]; q=np.clip((y1-yy)/(y1-y0),0,1); q=(q*q*(3-2*q)*a); n=.75+.5*cv.n
    cv.im[:]=cv.im*(1-(q*n)[...,None])+H(col)*(q*n)[...,None]
ruins(175,C['far'],3,(30,85)); smoke(505,215,26,230,C['smoke'],.10,1,lean=-70); smoke(745,200,20,250,C['smoke'],.10,2,lean=60)
if st!='comic': haze(120,300,C['dust'],.55 if st=='diesel' else .75)
ruins(150,C['mid'],8,(25,70),step=(40,80))
# airship
ax,ay=640,418; zc=C['mid'] if st!='sunset' else '#5c3640'
cv.flat([SM((ax-78,ay),(ax-50,ay+15),(ax,ay+20),(ax+55,ay+14),(ax+85,ay),(ax+55,ay-14),(ax,ay-20),(ax-50,ay-15)),P((ax-62,ay),(ax-88,ay+20),(ax-76,ay)),P((ax-62,ay),(ax-88,ay-20),(ax-76,ay)),P((ax-20,ay-19),(ax-15,ay-28),(ax+22,ay-28),(ax+27,ay-19))],zc,.95)
if st!='comic': haze(90,250,C['dust'],.45 if st=='diesel' else .7)
if st=='sunset': cv.glow(*SUN,300,'#ffb45a',.5)
# far wire posts
for i in range(9):
    x=425+i*44; cv.flat(LN(2.4,(x-6,128),(x+6,158)),C['near'],.9); cv.flat(LN(2.4,(x+6,128),(x-6,158)),C['near'],.9); cv.flat(LN(.9,(x,150),(x+22,143),(x+44,150)),C['near'],.9)
# water
cv.part(P((-10,-10),(-10,42),(1210,42),(1210,-10)),C['water'],8,tex=.5,ink=False)
for i in range(60):
    x=rnd.uniform(0,1200); y=rnd.uniform(4,38); L=rnd.uniform(12,50); cv.flat(LN(1,(x,y),(x+L,y)),C['dust'],.35 if st!='sunset' else .6*max(.15,1-abs(x-600)/420))
# ground: a muddy strip with shell holes and a trench in the middle
top=[(-20,132),(40,137),(420,137),(446,128),(470,104),(505,97),(540,105),(560,124),(585,128),(612,122),(630,92),(735,90),(748,120),(775,137),(1160,137),(1220,131)]
gr=P((-20,-20),*top,(1220,-20)); body=[('p',np.array([(-20,24),(20,14),(180,20),(420,9),(600,16),(820,8),(1010,20),(1220,14)][::-1]+[(x,y) for x,y in top],float))]
cv.part(body,C['dirt'],16,tex=1.3,ow=2)
for i in range(70):   # buried stones, bones, shell cases
    x=rnd.uniform(5,1195); ty=np.interp(x,[q[0] for q in top],[q[1] for q in top]); y=rnd.uniform(30,ty-16); r=rnd.uniform(1.8,6)
    cv.part(EL(x,y,r*1.4,r,rnd.uniform(-30,30)),rnd.choice([C['conc'],C['steel'],C['dirt'],C['near']]),2,ow=.7)
for x,y,rt in ((250,72,20),(890,60,-25),(545,60,70)):
    cv.T=(0,0,1,1); d=np.array([math.cos(math.radians(rt)),math.sin(math.radians(rt))])*13; q=np.array([x,y]); cv.part([LN(3.4,q-d,q+d)]+[EL(*(q+s*d+o),2.8,2.8) for s in (1,-1) for o in ((0,2),(1.5,-2))],'#c8bb98',1.6,ow=.7)
cv.flat(LN(5,*top),C['grass'],.55)
for x in range(-10,1210,3):
    if rnd.random()<.5:
        ty=np.interp(x,[q[0] for q in top],[q[1] for q in top]); cv.flat(LN(.9,(x,ty-1),(x+rnd.uniform(-3,3),ty+rnd.uniform(3,8))),C['grass'] if rnd.random()<.6 else C['near'],.9)
def beam(x0,y0,x1,y1,mat,dmg=0,rot=0):
    w,h=x1-x0,y1-y0; cx,cy=(x0+x1)/2,(y0+y1)/2; ca,sa=math.cos(math.radians(rot)),math.sin(math.radians(rot)); R=lambda p:[(cx+(a-cx)*ca-(b-cy)*sa,cy+(a-cx)*sa+(b-cy)*ca) for a,b in p]
    r=random.Random(int(x0*7+y0*13)); j=lambda:r.uniform(-.8,.8); e=[]
    N=max(2,int(w/14)); Mv=max(2,int(h/14)); nick=lambda:(r.uniform(1.5,4.5) if r.random()<.18+dmg*.4 else r.uniform(0,.7))
    e+=[(x0+w*i/N,y0+nick()) for i in range(N)]+[(x1-nick(),y0+h*i/Mv) for i in range(Mv)]+[(x1-w*i/N,y1-nick()) for i in range(N)]+[(x0+nick(),y1-h*i/Mv) for i in range(Mv)]
    cv.part(P(*R(e)),C[mat],3.2,tex=1.1,rust='#6b4227' if mat=='steel' else ('#5d5240' if mat=='conc' else None))
    ln=C['near'] if st!='comic' else '#0d0b0c'
    if mat=='brick':
        n=max(1,round(h/6.5))
        for i in range(1,n): cv.flat(LN(.9,*R([(x0+1,y0+h*i/n),(x1-1,y0+h*i/n)])),ln,.55)
        for i in range(n):
            x=x0+(4 if i%2 else 9)
            while x<x1-2: cv.flat(LN(.9,*R([(x,y0+h*i/n),(x,y0+h*(i+1)/n)])),ln,.55); x+=11
    elif mat=='wood':
        long=w>h; n=max(1,round((h if long else w)/5))
        for i in range(1,n): cv.flat(LN(.8,*R([(x0+1,y0+h*i/n+j()),(x1-1,y0+h*i/n+j())] if long else [(x0+w*i/n+j(),y0+1),(x0+w*i/n+j(),y1-1)])),ln,.6)
    elif mat=='steel':
        L=max(w,h); n=int(L/13)
        for i in range(n+1):
            q=(x0+4+(w-8)*i/max(1,n),cy) if w>h else (cx,y0+4+(h-8)*i/max(1,n)); cv.part(EL(*R([q])[0],1.5,1.5),C['steel'],1,ow=.5)
    else:
        for i in range(int(w*h/420)+1):
            x,y=r.uniform(x0+2,x1-2),r.uniform(y0+2,y1-2); cv.flat(LN(.7,*R([(x,y),(x+r.uniform(-5,5),y-r.uniform(2,6))])),ln,.5)
        if dmg:
            for i in range(3): cv.flat(LN(1.6,*R([(x0+w*(.2+.25*i),y1+3),(x0+w*(.2+.25*i)+r.uniform(-3,3),y1-4)])),'#5b3a26',1)
    if r.random()<.35+dmg:
        x,y=r.uniform(x0+w*.2,x1-w*.2),y1; p=[(x,y)]
        for i in range(4): x+=r.uniform(-4,4); y-=h/5; p.append((x,y))
        cv.flat(LN(1.2,*R(p)),'#120d0a',.85)
def bags(x,y,n,rows):
    for r_ in range(rows):
        for i in range(n-r_): 
            cx=x+i*17+r_*8.5; cy=y+4.5+r_*8.2; cv.part(SM((cx-9,cy-3.5),(cx-8.5,cy+3.4),(cx,cy+4.8),(cx+8.5,cy+3.4),(cx+9,cy-3.5),(cx,cy-4.6)),C['sand'],3.4,tex=1.1,ow=.9); cv.flat(LN(.7,(cx-6.5,cy+3),(cx-6.5,cy-3)),C['near'],.6)
def stairs(x0,y0,d,h=86,n=9):
    for i in range(n): x=x0+d*i*9.5; y=y0+i*h/n; beam(min(x,x+d*14),y+3,max(x,x+d*14),y+8,'wood')
    cv.part(LN(3.4,(x0,y0+1),(x0+d*n*9.5,y0+h)),C['wood'],2,ow=.8)
def tower(x0,d,hurt):          # d=1: the enemy is on the right
    X=lambda a:x0+a if d==1 else x0+300-a
    def bm(a,b,c,e,m,dm=0,rot=0): p,q=sorted((X(a),X(c))); beam(p,b,q,e,m,dm,rot*d)
    mats=['conc','brick','wood']; G=137; F=98
    # shaded interior so the rooms read against the sky
    for f in range(3):
        if hurt and f==2: continue
        if st!='comic': cv.flat(P((X(14),G+f*F),(X(286),G+f*F),(X(286),G+f*F+84),(X(14),G+f*F+84)),C['near'],.34 if st=='diesel' else .42,blur=5)
        else: cv.flat(P((X(14),G+f*F),(X(150),G+f*F),(X(95),G+f*F+84),(X(14),G+f*F+84)),'#0d0b0c',.92)
    for f in range(3):
        y=G+f*F; m=mats[f]
        for a in (98,196): bm(a-4,y,a+4,y+84,'steel' if f<2 else 'wood')
        stairs(X(26),y,d)
        bm(0,y,14,y+84,m)                                       # outer wall
        if not(hurt and f==2):
            bm(286,y,300,y+22,m); bm(286,y+64,300,y+84,m,.2)      # inner wall with a firing slot
        if f==0: bm(-8,y+84,308,y+98,'conc')
        elif f==1:
            if hurt: bm(-6,y+84,214,y+98,'steel')
            else: bm(-6,y+84,306,y+98,'steel')
        else:
            if hurt: bm(-6,y+84,120,y+95,'wood',.5)
            else: bm(-6,y+84,306,y+95,'wood')
    # lamp, posters
    lx,ly=X(150),G+F+84; cv.flat(LN(1,(lx,ly),(lx,ly-12)),C['near'],1); cv.part(P((lx-6,ly-17),(lx+6,ly-17),(lx+2,ly-11),(lx-2,ly-11)),C['steel'],1.5,ow=.6); cv.glow(lx,ly-19,48,'#ffc765',.6 if st!='comic' else .0); cv.flat(EL(lx,ly-18.5,2.6,2.2),'#ffe7a0',1)
    # flag on the roof
    fx=X(22); fy=G+3*F-3; col=('#a8322a','#2f62a3')[0 if d==1 else 1]; col=col if st!='comic' else ('#d2342a','#2b74c4')[0 if d==1 else 1]
    cv.part(LN(2.4,(fx,fy),(fx,fy+52)),C['steel'],1.4,ow=.7); s=1
    cv.part(P((fx+1,fy+51),(fx+s*16,fy+47),(fx+s*36,fy+50),(fx+s*30,fy+42),(fx+s*37,fy+36),(fx+s*28,fy+33),(fx+s*33,fy+27),(fx+s*15,fy+29),(fx+1,fy+30)),col,4,tex=1.2,ow=.9)
tower(70,1,False); tower(830,-1,True)
# trench in no man's land: planks, a dud bomb, sandbags, wire
for i in range(7): beam(630+i*15.5,90,641+i*15.5,118+(-1)**i*3,'wood')
bags(578,124,3,2); bags(738,128,2,2); bags(372,137,4,3); bags(760,137,3,3)
def wire(x0,x1,y):
    p=[]; n=int((x1-x0)/1.1)
    for i in range(n): a=i*.42; p.append((x0+(x1-x0)*i/n+7*math.cos(a),y+8+8*math.sin(a)))
    cv.flat(LN(1.0,*p),C['near'] if st!='comic' else '#0d0b0c',.95)
    for q in p[::9]: cv.flat(LN(.9,(q[0]-2,q[1]-2),(q[0]+2,q[1]+2)),C['near'] if st!='comic' else '#0d0b0c',.95)
wire(442,470,118); wire(548,582,124)
def rot(p,x,y,an):
    c_,s_=math.cos(math.radians(an)),math.sin(math.radians(an)); return [(x+a*c_-b*s_,y+a*s_+b*c_) for a,b in p]
BM=lambda p:rot(p,506,92,-20)          # a dud bomb, nose in the mud
cv.part(P(*BM([(-4,34),(-12,46),(-12,58),(-3,50),(3,50),(12,58),(12,46),(4,34)])),C['steel'],2.5,rust='#6b4227')
cv.part(SM(*BM([(0,0),(-10,9),(-11,24),(-5,40),(5,40),(11,24),(10,9)])),C['steel'],6,rust='#6b4227'); cv.part(LN(3,*BM([(-10.5,27),(10.5,27)])),'#a8322a',1.5,ow=.5)
# moles
G,F=137,98
mole(cv,0,'heavy',250,G,74,weapon='mg',aim=6,seed=1); mole(cv,0,'lean',306,G+F,76,weapon='launcher',aim=24,seed=2); mole(cv,0,'small',235,G+2*F,76,weapon='rifle',aim=4,seed=3)
mole(cv,1,'heavy',952,G+F,74,flip=True,weapon='mg',aim=8,seed=4); mole(cv,1,'small',905,G,76,flip=True,weapon='rifle',aim=10,seed=5); mole(cv,1,'lean',1020,G+2*F,76,flip=True,weapon='launcher',aim=0,seed=6)
if st=='comic': cv.flat([],'#000') if False else None
# rocket path
for i in range(15):
    k=i/14; x=372+k*445; y=272+k*330-k*k*250; cv.flat(EL(x,y,3.4-1.6*k,3.4-1.6*k),'#fff1cf',.95); 
# explosion that takes the top corner of the blue tower
ex,ey=868,372; r=random.Random(11)
def star(R0,R1,n,sd):
    q=random.Random(sd); p=[]
    for i in range(n*2):
        a=math.pi*i/n+q.uniform(-.06,.06); R=(R1 if i%2 else R0)*q.uniform(.78,1.15); p.append((ex+R*math.cos(a),ey+R*math.sin(a)*.92))
    return P(*p)
if st=='comic':
    smoke(ex-5,ey+20,52,95,'#0f0c0d',1,21,lean=30)
    for i in range(26):
        a=r.uniform(0,6.28); R=r.uniform(95,175); w=r.uniform(.03,.07); cv.flat(P((ex+60*math.cos(a-w),ey+60*math.sin(a-w)),(ex+R*math.cos(a),ey+R*math.sin(a)),(ex+60*math.cos(a+w),ey+60*math.sin(a+w))),'#0d0b0c',1)
    cv.flat(star(108,66,15,1),'#0d0b0c'); cv.flat(star(98,60,15,1),'#d2342a'); cv.flat(star(78,46,14,2),'#f0972e'); cv.flat(star(56,32,12,3),'#fbe08a'); cv.flat(star(32,18,10,4),'#fffbe8')
else:
    smoke(ex,ey+5,44,130,C['smoke'],.32,21,lean=40,n=70); cv.glow(ex,ey,240,'#ff8a2a',.75)
    fire=['#7a2c14','#c4501a','#f08a24','#ffc84a','#fff2bd']
    for li,(R0,cn) in enumerate(((66,46),(52,40),(40,32),(27,22),(15,12))):
        for i in range(cn):
            a=r.uniform(0,6.28); q=R0*math.sqrt(r.random()); cv.flat(EL(ex+q*math.cos(a),ey+q*math.sin(a)*.95-li,R0*r.uniform(.2,.38),R0*r.uniform(.2,.36)),fire[li],.75,blur=2.2)
    for i in range(70):
        a=r.uniform(0,6.28); R=r.uniform(50,165); L=r.uniform(3,14); x,y=ex+R*math.cos(a),ey+R*math.sin(a); cv.flat(LN(r.uniform(.8,2),(x,y),(x+L*math.cos(a),y+L*math.sin(a))),r.choice(fire[2:]),.95)
for i in range(16):
    a=r.uniform(-.5,3.7); R=r.uniform(62,140); x,y=ex+R*math.cos(a),ey+R*math.sin(a)*.8; w,h=r.uniform(5,17),r.uniform(4,8); beam(x-w,y-h/2,x+w*.6,y+h/2,r.choice(['wood','steel','brick','wood']),.3,r.uniform(0,180))
# rubble under the breach
for i in range(26):
    x=rnd.gauss(795,18); y=139+max(0,14-abs(x-795)*.5)*rnd.random(); s_=rnd.uniform(3,8); cv.part(P((x-s_,y),(x-s_*.5,y+s_),(x+s_*.6,y+s_*.8),(x+s_,y+.5)),rnd.choice([C['conc'],C['brick'],C['steel']]),2.2,ow=.9)
# foreground and air
if st=='sunset':
    haze(20,175,'#f0a35c',.33)
    cv.glow(*SUN,640,'#ff9a48',.30)
    yy,xx=np.mgrid[0:cv.h//4,0:cv.w//4].astype(np.float32); sx,sy=SUN[0],Ht-SUN[1]; an=np.arctan2(yy-sy,xx-sx); d_=np.hypot(yy-sy,xx-sx)
    ray=(np.sin(an*17+1)+np.sin(an*29+2)+np.sin(an*7))/3; ray=np.clip(ray,0,1)*np.clip(1-d_/620,0,1)*np.clip(d_/90,0,1)*.42
    ray=cv2.resize(cv2.GaussianBlur(ray,(0,0),3),(cv.w,cv.h))[...,None]; cv.im[:]=1-(1-np.clip(cv.im,0,1))*(1-ray*H('#ffb766'))
if st!='comic':
    for i in range(170): cv.flat(EL(rnd.uniform(0,1200),rnd.uniform(0,540),rnd.uniform(.5,1.5),rnd.uniform(.5,1.2)),C['smoke'] if i%3 else '#ffb45a',.55)
    yy,xx=np.mgrid[0:cv.h:8,0:cv.w:8].astype(np.float32); v=1-np.clip(np.hypot((xx-cv.w/2)/(cv.w*.62),(yy-cv.h/2)/(cv.h*.72))-.55,0,1)*.75; cv.im*=cv2.resize(v,(cv.w,cv.h))[...,None]
    l=cv.im.mean(2,keepdims=True); cv.im[:]=np.clip((l+(cv.im-l)*1.08-.5)*1.1+.51,0,1)
else:
    for i in range(420):   # ink spatter
        x,y=rnd.uniform(0,1200),rnd.uniform(0,540); cv.flat(EL(x,y,rnd.uniform(.4,1.8),rnd.uniform(.4,1.5)),'#0d0b0c' if i%3 else '#ecd9ae',.9)
img=Image.fromarray(cv.out(.5)).convert('RGBA')
# HUD in Rubik
FP='/root/style/fonts/Rubik%5Bwght%5D.ttf'
def font(sz,w=800): f=ImageFont.truetype(FP,int(sz*2)); f.set_variation_by_axes([w]); return f
hud=Image.new('RGBA',img.size,(0,0,0,0)); D=ImageDraw.Draw(hud); q2=lambda *a:[v*2 for v in a]
ink={'diesel':(30,24,18),'comic':(13,11,12),'sunset':(30,18,24)}[st]; pap={'diesel':(233,220,188),'comic':(244,230,196),'sunset':(255,228,186)}[st]
red,blue={'comic':((210,52,42),(43,116,196))}.get(st,((178,52,42),(54,106,172)))
def plate(x0,y0,x1,y1,al=175,edge=pap,cut=7):
    p=[(x0+cut,y0),(x1-cut,y0),(x1,y0+cut),(x1,y1-cut),(x1-cut,y1),(x0+cut,y1),(x0,y1-cut),(x0,y0+cut)]; p=[(a*2,b*2) for a,b in p]
    D.polygon(p,fill=ink+(al,)); D.line(p+[p[0]],fill=edge+(200,),width=3)
    if st!='comic':
        for a,b in ((x0+6,y0+6),(x1-6,y0+6),(x0+6,y1-6),(x1-6,y1-6)): D.ellipse(q2(a-1.4,b-1.4,a+1.4,b+1.4),fill=edge+(190,))
tx=lambda x,y,s,sz,col=pap,an='mm',w=800:D.text((x*2,y*2),s,font=font(sz,w),fill=col+(255,),anchor=an)
plate(16,12,330,46); D.rectangle(q2(100,24,318,34),fill=(0,0,0,130)); D.rectangle(q2(100,24,290,34),fill=red+(255,)); tx(58,29,'КРАСНЫЕ',12)
plate(870,12,1184,46); D.rectangle(q2(882,24,1100,34),fill=(0,0,0,130)); D.rectangle(q2(962,24,1100,34),fill=blue+(255,)); tx(1143,29,'СИНИЕ',12)
plate(560,10,640,56,200); tx(600,33,'24',27,w=900)
plate(496,16,552,48,150); tx(534,32,'6',13); D.line(q2(508,32,525,32),fill=pap+(255,),width=5); D.polygon(q2(503,32,512,26.5,512,37.5),fill=pap+(255,)); plate(648,16,704,48,150); tx(676,32,'ХОД 7',11)
def btn(cx,cy,R): plate(cx-R,cy-R,cx+R,cy+R,150,cut=9)
btn(48,492,30); btn(118,492,30)
D.polygon(q2(60,478,60,506,36,492),fill=pap+(235,)); D.polygon(q2(106,478,106,506,130,492),fill=pap+(235,))
btn(1152,492,30); D.polygon(q2(1152,474,1168,492,1158,492,1158,508,1146,508,1146,492,1136,492),fill=pap+(235,))
plate(960,470,1108,514,175); tx(972,485,'РЕАКТИВНЫЙ',11,an='lm'); tx(972,501,'ГРАНАТОМЁТ',11,an='lm'); tx(1092,492,'∞',20)
def tag(x,y,n,hp,col): w=font(9.5,700).getlength(n)/2+34; D.rounded_rectangle(q2(x-w/2,y-7,x+w/2,y+7),6,fill=ink+(185,)); D.rectangle(q2(x-w/2,y-7,x-w/2+4,y+7),fill=col+(255,)); tx(x-w/2+8,y,n,9.5,an='lm',w=700); tx(x+w/2-4,y,str(hp),9.5,(255,209,110),'rm',900)
yy_=lambda y:540-y
tag(250,yy_(218),'Бур',100,red); tag(235,yy_(414),'Нюх',64,red); tag(952,yy_(316),'Лопух',82,blue); tag(905,yy_(212),'Ямка',45,blue); tag(1030,yy_(418),'Хвост',31,blue)
tag(306,yy_(321),'Копуша',88,red); D.polygon(q2(299,201,313,201,306,209),fill=(255,209,110,255))
img=Image.alpha_composite(img,hud)
if st=='comic':
    T=Image.new('RGBA',(620,260),(0,0,0,0)); d=ImageDraw.Draw(T); d.text((310,130),'БА-БАХ!',font=font(52,900),fill=(251,224,138,255),stroke_width=14,stroke_fill=(13,11,12,255),anchor='mm'); T=T.rotate(9,resample=Image.BICUBIC); img.alpha_composite(T,(1270,190))
    d=ImageDraw.Draw(img); d.rectangle((0,0,2399,1079),outline=(13,11,12,255),width=12)
img.convert('RGB').save(out)
