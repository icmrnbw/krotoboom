import numpy as np, math, random
from eng import *
PAL={
 'diesel':dict(fur='#5b4a3d',furl='#7d6856',skin='#a58372',claw='#cfc2a4',coat=('#6a6540','#5a6470'),coatd=('#4a4730','#3f4853'),band=('#a8322a','#2f62a3'),steel='#6d6a5c',steelb='#5c6873',leather='#4d3524',metal='#5d5a55',wood='#6e4c30',eye='#e9d9a2',nose='#33262a',cloth='#b8a988'),
 'comic':dict(fur='#7a6a5c',furl='#b5a48c',skin='#d9b9a0',claw='#f1e6cc',coat=('#8b8a5a','#7d8f9c'),coatd=('#5f5f40','#56666f'),band=('#d2342a','#2b74c4'),steel='#a9a58e',steelb='#93a4ad',leather='#6d4c32',metal='#8d8a84',wood='#8c6240',eye='#fff2b8',nose='#2a1e20',cloth='#e6dac0'),
}
PAL['sunset']=dict(PAL['diesel'],band=('#ff4a38','#4a9bff'))
def mole(cv,team,kind,x,y,h,flip=False,weapon=None,aim=0,seed=0):
    c=PAL[cv.style]; rnd=random.Random(seed+team*7+{'heavy':11,'lean':37,'small':61}[kind])
    k=h/100*(0.86 if kind=='small' else 1); cv.T=(x-(50*k if not flip else -50*k),y,k,-1 if flip else 1)
    kx={'heavy':1.24,'lean':.92,'small':1.0}[kind]; hy={'heavy':-4,'lean':5,'small':-2}[kind]
    B=lambda p:[(50+(a-50)*kx,b+(hy*b/60 if b>20 else 0)) for a,b in p]
    U=lambda p:[(a+(2 if kind=='heavy' else 0),b+hy) for a,b in p]
    coat,coatd,band=c['coat'][team],c['coatd'][team],c['band'][team]
    # pack and bedroll on the back
    cv.part(SM(*B([(20,30),(17,46),(21,60),(34,62),(38,44),(34,28)])),c['leather'],5)
    cv.part(EL(*B([(25,64)])[0],10,6,12),c['cloth'],4); cv.part(LN(1.6,*B([(22,58),(21,70)])),c['leather'],1,ink=False)
    # boots and trousers
    for bx in (39,60):
        cv.part(SM((bx-8,8),(bx-7,22),(bx+7,22),(bx+8,8)),coatd,4)
        cv.part(SM((bx-9,0),(bx-10,9),(bx-3,13),(bx+6,10),(bx+15,6),(bx+15,0)),c['leather'],3.5)
        cv.flat(P((bx-9,-.5),(bx-9,1.6),(bx+14.5,1.6),(bx+14.5,-.5)),'#15100d',.8)
    # greatcoat
    cv.part(SM(*B([(27,13),(25,30),(27,48),(35,62),(50,66),(64,60),(71,46),(72,28),(75,12),(62,9),(50,11),(38,8)])),coat,11,tex=.8)
    cv.flat(LN(1.3,*B([(57,62),(60,40),(59,12)])),'#1a1410',.55)
    for by in (22,44,52): cv.part(EL(*B([(63,by)])[0],1.5,1.5),c['metal'],1,ow=.4)
    cv.part(LN(5,*B([(26.5,33),(45,30),(72,33)])),c['leather'],2.5); cv.part(P(*B([(55,28.5),(62,28.5),(62,35),(55,35)])),c['metal'],2,ow=.5)
    for px in (36,46): cv.part(P(*B([(px-4,24),(px+4,23.5),(px+4,31),(px-4,31.5)])),c['leather'],2)
    # head: a real mole's wedge, no neck
    head=SM(*U([(31,58),(31,72),(38,86),(52,90),(65,83),(76,72),(88,65),(95,62),(95,57),(88,53),(76,50),(64,46),(48,46)]))
    cv.part(head,c['fur'],9,tex=.9)
    cv.part(SM(*U([(62,54),(72,60),(86,59.5),(93,58),(87,53.5),(76,50.5),(66,48)])),c['furl'],4,ink=False,tex=.7)
    # fur strokes
    hp=head[1]
    for i in range(130):
        t=rnd.random(); a=rnd.uniform(36,84); b=rnd.uniform(50,86)
        # keep inside the wedge
        top=90-(max(0,a-52))*.62; bot=47+max(0,a-70)*.25
        if b>top-4 or b<bot+3: continue
        L=rnd.uniform(2.5,5.5); cv.flat(LN(.55,*U([(a,b),(a-L,b-L*.45)])),c['furl'] if rnd.random()<.45 else '#241a14',.45)
    for i in range(16):
        a=rnd.uniform(33,46); cv.flat(LN(.8,*U([(a,50+rnd.uniform(-3,3)),(a-3,45+rnd.uniform(-3,2))])),c['fur'],.95)
    # collar up around the neck
    cv.part(SM(*U([(30,46),(28,57),(36,60),(50,54),(62,54),(66,50),(63,43),(48,42)])),coatd,4,tex=.8)
    # mouth: a tight line and two worn teeth
    cv.flat(LN(1.1,*U([(90,55),(82,53.5),(74,55.5),(70,58.5)])),'#1a0f0d',.95)
    for tx in (83.5,86.8): cv.part(P(*U([(tx,53.6),(tx+2.6,54),(tx+2.4,49.5),(tx+.4,49.6)])),c['claw'],1,ow=.45)
    cv.part(EL(*U([(94.5,60)])[0],4.0,3.5,-12),c['nose'],2.2,tex=.2,bump=1.4); cv.flat(EL(*U([(94,61.6)])[0],1.2,.7),'#c9b6b0',.6)
    for i in range(4): cv.flat(LN(.4,*U([(84,57+i*.8),(80-i,64-i*4.2+2)])),'#0f0b0a',.55)
    # small narrowed eye under a heavy brow
    cv.flat(SM(*U([(61,70),(66,73.5),(73,70),(67,67)])),'#120c0a',.95)
    cv.flat(EL(*U([(67.6,69.7)])[0],2.5,1.5),c['eye'],1); cv.flat(EL(*U([(68.4,69.7)])[0],.95,1.45),'#0b0706',1)
    cv.part(SM(*U([(56,73.5),(62,78),(70,74.5),(75.5,69.5),(69,71.3),(62,73)])),c['fur'],2,ow=.6)
    if cv.style=='sunset': cv.glow(*U([(67.6,69.7)])[0],5,'#ffcf6a',.8)
    if kind=='lean':   # an old scar through the brow
        cv.flat(LN(1.3,*U([(63,82),(66.5,74),(72,61)])),'#c08876',.95)
        for q in ((64.6,78),(69.6,66.5)): cv.flat(LN(.6,*U([(q[0]-2.2,q[1]-.8),(q[0]+2.2,q[1]+.8)])),'#c08876',.9)
    if kind=='heavy':  # grey stubble and a chewed match
        for i in range(60):
            a=rnd.uniform(66,84); b=rnd.uniform(48.5,53); cv.flat(LN(.45,*U([(a,b),(a-.8,b-2.2)])),'#c9bca6' if i%2 else '#2a201a',.8)
        cv.flat(LN(1.1,*U([(86,54),(95,50)])),'#d8bd84',1); cv.flat(EL(*U([(95.5,49.8)])[0],1.3,1.1),'#3b1b14',1)
    if kind=='small':  # field dressing over one ear
        cv.part(SM(*U([(33,64),(36,76),(47,80),(52,76),(42,70),(38,60)])),c['cloth'],2.5); cv.flat(EL(*U([(41,72)])[0],3,2.2),'#7d2019',.75)
    # helmet: brimmed steel pot for red, crested round helmet for blue
    if team==0:
        cv.part(SM(*U([(31,80),(34,92),(45,99),(57,97),(66,88),(68,80),(50,79)])),c['steel'],8,tex=1,rust='#6b4227',bump=1.2)
        cv.part(SM(*U([(20,79),(28,84),(48,84.5),(66,81),(79,73.5),(70,75),(50,78.5),(30,77)])),c['steel'],3,tex=1,rust='#6b4227')
        cv.part(LN(3.2,*U([(33,85.5),(48,87.5),(66,84)])),band,1.5,ow=.5)
    else:
        cv.part(SM(*U([(32,76),(33,90),(43,99),(55,98),(65,89),(68,79),(50,79)])),c['steelb'],8,tex=1,rust='#59493d',bump=1.2)
        cv.part(SM(*U([(35,93),(42,103),(52,104),(63,93),(54,99),(44,99)])),c['steelb'],2.5,tex=1)
        cv.part(SM(*U([(24,73),(31,79),(36,80),(33,74)])),c['steelb'],2.5); cv.part(SM(*U([(60,81),(70,79),(78,73),(69,75.5),(60,78)])),c['steelb'],2.5)
        cv.part(EL(*U([(57,88)])[0],4.6,4.6),band,2,ow=.5)
        # goggles on the brim
        cv.part(LN(3.2,*U([(34,82),(48,84),(66,81)])),c['leather'],1.5,ow=.4)
    for i in range(5): a=rnd.uniform(37,60); b=rnd.uniform(86,95); cv.flat(LN(.5,*U([(a,b),(a+rnd.uniform(2,5),b+rnd.uniform(-2,2))])),'#cfc6b2' if i%2 else '#191310',.5)
    # weapon
    ca,sa=math.cos(math.radians(aim)),math.sin(math.radians(aim)); px,py=(62,41+hy*.5)
    R=lambda p:[(px+(a-px)*ca-(b-py)*sa,py+(a-px)*sa+(b-py)*ca) for a,b in p]
    # arm and digging hands
    def hand(cx,cy,r,rot):
        for j in range(4):
            an=math.radians(rot+(j-1.5)*21); a0=(cx+math.cos(an)*r*.6,cy+math.sin(an)*r*.6); a1=(cx+math.cos(an)*r*1.95,cy+math.sin(an)*r*1.95-1); nx,ny=-math.sin(an)*1.7,math.cos(an)*1.7
            cv.part(P((a0[0]+nx,a0[1]+ny),a1,(a0[0]-nx,a0[1]-ny)),c['claw'],1.3,ow=.5,tex=.9)
        cv.part(EL(cx,cy,r*1.05,r*.86,rot),c['skin'],4,tex=1)
    h2=R([(82,36.5)])[0]; h1=R([(60,35.5)])[0]
    cv.part(LN(10,(58,52+hy*.6),(70,42+hy*.5),h2),coatd,4,tex=.8); hand(h2[0],h2[1],6.4,35+aim)
    if weapon=='launcher':
        cv.part(P(*R([(22,38),(96,38),(96,46),(22,46)])),c['metal'],4,tex=1,rust='#6b4227'); cv.part(P(*R([(94,35.5),(103,34),(103,50),(94,48.5)])),c['metal'],3,rust='#6b4227')
        for q in (34,58,80): cv.part(P(*R([(q,37),(q+3,37),(q+3,47),(q,47)])),c['leather'],1.5,ow=.5)
        cv.part(P(*R([(66,46),(72,46),(72,51),(66,51)])),c['metal'],1.5)
    elif weapon=='mg':
        cv.part(P(*R([(26,34),(44,38),(44,44),(26,43)])),c['wood'],3); cv.part(P(*R([(42,36),(76,37),(76,46),(42,46)])),c['metal'],3,tex=1)
        cv.part(P(*R([(76,38.5),(110,39.5),(110,43.5),(76,44.5)])),c['metal'],2); cv.part(EL(*R([(62,33)])[0],8.5,8.5),c['metal'],4,rust='#6b4227'); cv.part(P(*R([(107,38),(113,38),(113,45),(107,45)])),c['metal'],1.5)
    else:
        cv.part(P(*R([(24,33),(46,38),(50,43),(44,44.5),(24,42)])),c['wood'],3); cv.part(P(*R([(44,38.5),(82,40),(82,44.5),(46,44.5)])),c['wood'],2.5)
        cv.part(P(*R([(56,43),(108,43),(108,45.5),(56,45.5)])),c['metal'],1.4); cv.part(P(*R([(106,41.4),(124,43),(106,44)])),'#a9a59b',1.2,ow=.5)
    s0=B([(40,54)])[0]; el=(47*1.0,33+hy*.4)
    cv.part(LN(14.5,s0,el,(h1[0]-4,h1[1])),coat,6,tex=.8)
    m=((s0[0]+el[0])/2,(s0[1]+el[1])/2); d=np.array(el)-np.array(s0); d/=np.hypot(*d)
    cv.part(LN(15.4,(m[0]-d[0]*.2,m[1]-d[1]*.2),(m[0]+d[0]*.2,m[1]+d[1]*.2)),band,5,tex=.5,ow=.5)
    hand(h1[0],h1[1],7.2,20+aim)
    cv.T=(0,0,1,1)
if __name__=='__main__':
    import sys
    from PIL import Image
    o=[]
    for st in ('diesel','comic','sunset'):
        cv=Cv(900,200,3,st,sun=(450,120)); cv.im[:]=H({'diesel':'#a89d84','comic':'#e6dcc4','sunset':'#a5603f'}[st])
        for i,(t,k,w) in enumerate([(0,'heavy','mg'),(0,'lean','launcher'),(0,'small','rifle'),(1,'heavy','mg'),(1,'lean','launcher'),(1,'small','rifle')]): mole(cv,t,k,75+i*150,20,150,flip=t==1,weapon=w,aim=8)
        o.append(cv.out(.75))
    Image.fromarray(np.vstack(o)).save(sys.argv[1])
