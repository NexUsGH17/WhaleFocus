"""Refit BakeCast output with NumPy. Usage: python FitHands.py input_dir new_dir.
Never overwrite source meshes. Measurements are in rig-space millimetres.
"""
import sys, struct, heapq
from pathlib import Path
import numpy as np

# Wrist centre, middle fingertip and transverse axis toward thumb (mirrored X).
profiles = {
 'ds': ((310,682,51),(406,563,43),(-42,3,66)),
 'gpt': ((296,679,57),(365,575,37),(-36,0,68)),
 'claude': ((296,632,46),(366,498,36),(-29,0,72)),
 'glm': ((304,646,29),(378,523,20),(-32,0,68)),
 'kimi': ((241,659,37),(271,535,53),(-15,0,75)),
 'qwen': ((343,718,143),(434,620,145),(-30,0,75)),
 'gemini': ((335,667,-2),(429,548,-37),(-36,0,65)),
 'grok': ((356,672,25),(446,534,3),(-25,0,76)),
}
def unit(v):return v/np.linalg.norm(v)
def ease(v,l,h):
    t=np.clip((v-l)/(h-l),0,1)
    return t*t*(3-2*t)
def dist(p,a,b):
    u=b-a
    return np.linalg.norm(p-a-np.clip((p-a)@u/(u@u),0,1)[:,None]*u,axis=1)

def walk(graph,seeds):
    d=np.full(len(graph),np.inf)
    d[seeds]=0
    queue=[(0,i) for i in np.flatnonzero(seeds).tolist()]
    while queue:
        value,i=heapq.heappop(queue)
        if value>d[i]:continue
        for j,length in graph[i]:
            if value+length<d[j]:
                d[j]=value+length
                heapq.heappush(queue,(d[j],j))
    return d

def partition(T,pts,gap):
    # Minimum-length seam on the dual graph. Hard anchors stop the cut
    # from removing fingers; only the uncertain band can change sides.
    score=gap[T].mean(axis=1)
    band=np.flatnonzero(abs(score)<94)
    if not len(band):return score>0
    source,sink=len(band),len(band)+1
    node=np.where(score>0,source,sink)
    node[band]=np.arange(len(band))
    g=[[] for _ in range(sink+1)]
    def edge(i,j,cap):
        a,b=[j,cap,None],[i,cap,None]
        a[2]=b;b[2]=a;g[i].append(a);g[j].append(b)
    for i,val in enumerate(score[band]):
        edge(i,source if val>0 else sink,abs(val)*.014)
    shared={}
    for face,(a,b,c) in enumerate(T.tolist()):
        for u,v in ((a,b),(b,c),(c,a)):
            key=(min(u,v),max(u,v))
            if key not in shared:shared[key]=face;continue
            i,j=node[face],node[shared[key]]
            if i!=j and min(i,j)<source:edge(i,j,float(np.linalg.norm(pts[u]-pts[v])))
    def send(i,amount):
        if i==sink:return amount
        while cursor[i]<len(g[i]):
            arc=g[i][cursor[i]]
            j,cap,rev=arc
            if cap>1e-6 and level[j]==level[i]+1:
                moved=send(j,min(amount,cap))
                if moved>1e-6:
                    arc[1]-=moved;rev[1]+=moved
                    return moved
            cursor[i]+=1
        return 0
    while True:
        level=[-1]*len(g);level[source]=0
        queue=[source]
        for i in queue:
            for j,cap,_ in g[i]:
                if cap>1e-6 and level[j]<0:
                    level[j]=level[i]+1;queue.append(j)
        if level[sink]<0:break
        cursor=[0]*len(g)
        while send(source,1e9)>1e-6:pass
    return np.array(level)[node]>=0

def bake(file,out):
    raw=bytearray(file.read_bytes())
    if struct.unpack_from('<ii',raw)!=(0x57464331,54):raise ValueError(file)
    offset=8
    names=[];bones={};where={}
    for _ in range(54):
        length=raw[offset];name=raw[offset+1:offset+1+length].decode()
        offset+=length+5
        names.append(name);where[name]=offset
        bones[name]=np.array(struct.unpack_from('<3f',raw,offset))*1000
        offset+=12
    count=struct.unpack_from('<i',raw,offset)[0];offset+=4
    data=np.frombuffer(raw,dtype='3f,3f,2f,'+','.join(['u1,f']*4),count=count,offset=offset)
    offset+=52*count
    tri=np.frombuffer(raw,dtype='<i4',count=240000,offset=offset+4).reshape(-1,3)
    pts,inv=np.unique(data['f0']*1000,axis=0,return_inverse=True)
    inv=inv.reshape(-1)
    T=inv[tri]
    # Weld positions solely for graph traversal. Keep UV and normal seams intact.
    edges=np.unique(np.sort(np.concatenate((T[:,[0,1]],T[:,[1,2]],T[:,[2,0]])),axis=1),axis=0)
    graph=[[] for _ in pts]
    for (i,j),length in zip(edges.tolist(),np.linalg.norm(pts[edges[:,0]]-pts[edges[:,1]],axis=1).tolist()):
        graph[i].append((j,length));graph[j].append((i,length))
    idx=np.stack([data['f'+str(3+2*k)] for k in range(4)],axis=1)
    orig=np.stack([data['f'+str(4+2*k)] for k in range(4)],axis=1)
    weights=np.zeros((count,54),dtype=np.float32)
    np.add.at(weights,(np.arange(count)[:,None],idx),orig)
    x,y,z=pts.T
    arms=[]
    for side,sign in [('Left',-1),('Right',1)]:
        arm=bones[side+'Arm'];elbow=bones[side+'ForeArm'];joint=bones[side+'Hand']
        wrist,tip,thumb=np.array(profiles[file.stem])*[sign,1,1]
        if side=='Right':
            if file.stem=='gemini':wrist=np.array([338,665,10]);tip=np.array([411,563,-7])
            if file.stem=='kimi':wrist=np.array([236,659,37]);tip=np.array([264,534,52])
            if file.stem=='glm':tip=np.array([404,522,26])
        # Retain original lengths so desk reach and the elbow limits stay valid.
        forward=unit(tip-wrist)
        across=unit(thumb-forward*(forward@thumb))
        hand=names.index(side+'Hand')
        for lane in range(4):
            for j in range(4):
                pos=joint+forward*(64+j*20)+across*((1.5-lane)*17)
                struct.pack_into('<3f',raw,where[names[hand+1+lane*4+j]],*(pos*.001))
        upper=dist(pts,arm,elbow);lower=dist(pts,elbow,wrist)
        palm=dist(pts,wrist,tip)
        axis=unit(wrist-elbow)
        along=(pts-wrist)@axis
        rad=np.minimum(np.minimum(upper,lower),palm)
        # Trace a narrow band of arm surface. A nearby strand cannot cross
        # the empty space separating it from a sleeve or palm.
        seeds=(rad<34)&(y<arm[1]-55)&(sign*x>145)&(z>np.minimum(wrist[2],elbow[2])-56)
        for a,b in [(arm*.70+elbow*.30,elbow),(elbow,wrist),(wrist,tip)]:
            for v in np.linspace(a,b,15):
                distance=np.linalg.norm(pts-v,axis=1)
                if distance.min()<74:seeds[distance.argmin()]=True
        outside=(rad>122)|(sign*x<102)|(y>arm[1]+35)|(z<np.minimum(elbow[2],wrist[2])-103)
        outside|=(along>25)&(palm>80)
        inside=walk(graph,seeds&~outside);away=walk(graph,outside)
        valid=np.isfinite(inside)
        gap=np.full(len(pts),-500.)
        gap[valid]=away[valid]-inside[valid]
        influence=ease(gap,-43,40)

        # Smooth the boundary on the surface, never through nearby layers.
        ii,jj=edges.T
        for _ in range(5):
            avg=np.bincount(ii,weights=influence[jj],minlength=len(pts))+np.bincount(jj,weights=influence[ii],minlength=len(pts))
            influence=.50*influence+.50*avg/np.maximum(1,np.bincount(edges.ravel(),minlength=len(pts)))
        # Cut the narrow bridges created where the generator fused a lock
        # or hem to a sleeve. Do not stretch shared seam vertices across the room.
        fall=ease(arm[1]-y,62,135)
        shoulder=ease(x*sign,94,162)*ease(arm[1]-y,-44,68)
        soft=influence*shoulder
        region=partition(T,pts,np.clip(gap,-200,200))
        fore=ease((pts-elbow)@unit(wrist-arm),-58,58)[inv]
        palmWeight=ease(along,-18,32)[inv]*fore
        arms.append((hand,region,fall[inv],soft[inv],fore,palmWeight))
    # Group triangle corners by surface. The same vertex may now need two
    # copies with equal UVs and normals but different skinning coefficients.
    owner=np.zeros(len(tri),np.int32)
    for hand,region,*_ in arms:owner[region]=hand
    labels=np.repeat(owner[:,None],3,axis=1)
    for hand,_,fall,*_ in arms:labels[(labels==hand)&(fall[tri]==0)]=0
    keys=tri.astype(np.int64)+count*labels
    unique,newTri=np.unique(keys,return_inverse=True)
    original=unique%count
    data2=data[original].copy()
    final=weights[original]
    for hand,region,fall,soft,fore,palmWeight in arms:
        lower=fall[original]
        mass=soft[original]*(1-lower)+lower*(unique//count==hand)
        old=final[:,hand-2:hand+1].sum(axis=1)
        use=(mass>0)|(old>0)
        final[:,hand-2:hand+1]=0
        orphan=use&(final.sum(axis=1)<.01)
        final[orphan]=0
        final[orphan,names.index('Spine2')]=1
        final[use]*=((1-mass[use])/final[use].sum(axis=1))[:,None]
        final[:,hand-2]=mass*(1-fore[original])
        final[:,hand-1]=mass*(fore[original]-palmWeight[original])
        final[:,hand]=mass*palmWeight[original]
        print(file.stem,hand,'released',sum((old>.25)&(mass<.05)),'hand',sum(final[:,hand]>.7))
        assert sum(final[:,hand]>.7)>40
    top=np.argsort(-final,axis=1)[:,:4]
    w=np.take_along_axis(final,top,axis=1)
    w/=w.sum(axis=1,keepdims=True)
    assert np.isfinite(w).all() and (w>=0).all()
    for k in range(4):
        data2['f'+str(3+2*k)]=top[:,k]
        data2['f'+str(4+2*k)]=w[:,k]
    out.write_bytes(raw[:offset-52*count-4]+struct.pack('<i',len(data2))+data2.tobytes()+
        struct.pack('<i',240000)+newTri.astype('<i4').tobytes()+raw[offset+4+240000*4:])

if __name__=='__main__':
    if len(sys.argv) not in (3,4):raise ValueError('FitHands.py input_dir output_dir [character]')
    source,dest=map(Path,sys.argv[1:3])
    if source.resolve()==dest.resolve():raise ValueError('use a separate output directory')
    dest.mkdir(exist_ok=True)
    selected=[sys.argv[3].lower()] if len(sys.argv)==4 else profiles
    for name in selected:
        if name not in profiles:raise ValueError('unknown cast member')
        bake(source/(name+'.bytes'),dest/(name+'.bytes'))
