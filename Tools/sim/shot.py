import json,sys,glob,os,math
from PIL import Image,ImageDraw,ImageFont
FONT='/home/claude/parkwash/Assets/Resources/CounterFont.ttf'; fc={}
def font(s):
    s=max(4,int(round(s))); fc.setdefault(s,None) or fc.__setitem__(s,ImageFont.truetype(FONT,s)); return fc[s]
tc={}
def tex(d):
    k=d['tex'] or d['t']
    if k in tc: return tc[k]
    if d['tex']: f,w,h=d['tex'].split('|'); im=Image.frombytes('RGBA',(int(w),int(h)),open(f,'rb').read()).transpose(Image.FLIP_TOP_BOTTOM)
    elif k.startswith('file:'): im=Image.open(k[5:]).convert('RGBA')
    else: im=None
    tc[k]=im; return im
def bbox(d):
    a,b,tx,c,e,ty=d['m']; x,y,w,h=d['r']; return a*x+tx,e*y+ty,a*w,e*h
def tbox(d):
    x,y,w,h=bbox(d); s=d['m'][0]*d['z']; f=font(s); tw=max(f.getlength(l) for l in d['s'].split('\n')); th=s*.86; al=d['al']
    X=x if al%3==0 else x+(w-tw)/2 if al%3==1 else x+w-tw; Y=y if al//3==0 else y+(h-th)/2 if al//3==1 else y+h-th
    return X,Y,tw,th
def render(p):
    J=json.load(open(p)); W,H=J['w'],J['h']; bg=Image.open('/home/claude/pmodels/'+('s_land.png' if W>H else 's_port.png')).convert('RGB').resize((W,H)); im=bg.convert('RGBA')
    for d in J['d']:
        col=tuple(int(max(0,min(1,v))*255) for v in d['c'])
        if col[3]==0: continue
        L=None; x,y,w,h=bbox(d)
        if d['k']=='T':
            X,Y,tw,th=tbox(d); s=d['m'][0]*d['z']; box=(int(X-4),int(Y-s*.3),int(X+tw+8),int(Y+s*1.3)); L=Image.new('RGBA',(box[2]-box[0],box[3]-box[1]),(0,0,0,0)); ImageDraw.Draw(L).text((X-box[0],Y-box[1]+th/2),d['s'],fill=col,font=font(s),anchor='lm'); im.alpha_composite(L,(max(0,box[0]),max(0,box[1])),(max(0,-box[0]),max(0,-box[1]))) if box[0]<W and box[1]<H and box[2]>0 and box[3]>0 else None; continue
        if w<1 or h<1: w=max(w,1);h=max(h,1)
        if abs(d['m'][1])>1e-3: continue
        t=None if d['k']=='R' or d['t']=='white' else tex(d)
        w,h=int(round(w)),int(round(h)); x,y=int(round(x)),int(round(y))
        if x>=W or y>=H or x+w<=0 or y+h<=0: continue
        if t is None:
            L=Image.new('RGBA',(w,h),(0,0,0,0)); r=d['br']*d['m'][0]; dr=ImageDraw.Draw(L)
            if d['bw']>0: dr.rounded_rectangle((0,0,w-1,h-1),min(r,w/2,h/2),outline=col,width=max(1,int(d['bw']*d['m'][0])))
            else: dr.rounded_rectangle((0,0,w-1,h-1),min(r,w/2,h/2),fill=col)
        else:
            if d['fit']: q=min(w/t.width,h/t.height); nw,nh=max(1,int(t.width*q)),max(1,int(t.height*q)); x+=(w-nw)//2; y+=(h-nh)//2; w,h=nw,nh
            L=t.resize((w,h)); r,g,b,A=L.split(); L=Image.merge('RGBA',(r.point(lambda v:v*col[0]//255),g.point(lambda v:v*col[1]//255),b.point(lambda v:v*col[2]//255),A.point(lambda v:v*col[3]//255)))
        im.alpha_composite(L,(max(0,x),max(0,y)),(max(0,-x),max(0,-y)))
    out=p[:-5]+'.png'; im.convert('RGB').save(out)
    # preklapanja: tekstovi (bez crnih rubova)
    T=[(d,tbox(d)) for d in J['d'] if d['k']=='T' and d['c'][3]>.35 and max(d['c'][:3])>.05 and len(d['s'].strip())>0]
    res='n_rez' in p or 'q_m' in p or 'r_p' in p; bad=[]
    if res: T=[t for t in T if t[0]['by'] in('RoundResults','PauseMenu')]
    for i,(d,a) in enumerate(T):
        if a[0]<-2 or a[1]<-2 or a[0]+a[2]>W+2 or a[1]+a[3]>H+2: bad.append(('VAN EKRANA',d['s']))
        for e,b in T[i+1:]:
            if d['s']==e['s']: continue
            ox=min(a[0]+a[2],b[0]+b[2])-max(a[0],b[0]); oy=min(a[1]+a[3],b[1]+b[3])-max(a[1],b[1])
            if ox>4 and oy>.12*min(a[3],b[3]) and 'ViewerTags' not in (d['by'],e['by']) : bad.append((d['by'],d['s'],e['by'],e['s']))
    small=[(d['s'],round(d['m'][0]*d['z'])) for d,_ in T if d['m'][0]*d['z']<15 and d['by']!='ViewerTags']
    print(os.path.basename(out),'OK' if not bad else bad[:6], ('SITNO '+str(small[:4])) if small else '')
for p in sorted(glob.glob('shots/*.json')): render(p)
