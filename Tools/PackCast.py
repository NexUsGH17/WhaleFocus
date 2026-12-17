from pathlib import Path
import struct,re,collections
def table(b):
 off=struct.unpack_from(">Q",b,32)[0]
 pos=b.index(b'\0',48)+6
 def take(fmt):
  nonlocal pos
  value=struct.unpack_from('<'+fmt,b,pos);pos+=struct.calcsize('<'+fmt);return value
 types=[]
 for i in range(take("i")[0]):
  t=take("iBh")[0];types.append(t);pos+=32 if t==114 else 16
 count=take("i")[0];assert 0<count<10000,(count,types,pos)
 for i in range(count):
  pos=(pos+3)&~3
  id,start,size,typ=take("qQIi")
  yield id,types[typ],off+start,size,pos-24

# Only this exact 6000.6.10f1 layout. Fail closed if input changes.
def clean(shared,stream,level):
 rows=list(table(shared))
 assert len(rows)==452 and rows[0][-1]==484 and struct.unpack_from('<i',shared,478)[0]==452
 assert rows[218][:2]==(219,1) and b'DSCharacter' in shared[rows[218][2]:rows[218][2]+rows[218][3]]
 assert [i for i,t,*_ in rows if t==43]==list(range(116,156))
 assert [i for i,t,*_ in rows if t==28]==list(range(100,116))
 keep={1,9,156,157,158,159,160,161}
 oldoff=struct.unpack_from('>Q',shared,32)[0]
 nremoved=(len(rows)-len(keep))*24
 newoff=oldoff-nremoved
 header=bytearray(shared[:484])
 struct.pack_into('<i',header,478,len(keep))
 body=bytearray()
 for i,t,start,size,pos in rows:
  if i not in keep:continue
  chunk=bytearray(shared[start:start+size])
  if i==161:
   a=chunk.index(b'sharedassets0.assets.resS')
   ofs,n=struct.unpack_from('<QI',chunk,a-16)
   assert ofs==28311552 and n==524280 and len(stream)-ofs-n<16
   sky=stream[ofs:ofs+n]
   struct.pack_into('<Q',chunk,a-16,0)
  body.extend(b'\0'*(-len(body)%8))
  row=bytearray(shared[pos:pos+24])
  struct.pack_into('<Q',row,8,len(body))
  header.extend(row);body.extend(chunk)
 header.extend(shared[rows[-1][-1]+24:oldoff]);assert len(header)==newoff
 struct.pack_into('>IQQ',header,20,struct.unpack_from('>I',shared,20)[0]-nremoved,len(header)+len(body),newoff)
 result=header+body
 assert {a[0] for a in table(result)}==keep
 for i,t,start,size,pos in table(result):
  assert start+size<=len(result) and start%8==0
  if i!=161:
   original=rows[i-1][2]
   assert result[start:start+size]==shared[original:original+size]
 assert not any(tag in result for tag in [b'Teacher_',b'mixamorig:',b'DeepSeek',b'DSCharacter',b'Tripo_'])
 boot=bytearray(level)
 obj=[a for a in table(boot) if a[1]==114]
 assert len(obj)==1
 ptr=obj[0][2]+obj[0][3]-12
 assert struct.unpack_from('<iq',boot,ptr)==(2,219)
 boot[ptr:ptr+12]=bytes(12)
 return result,sky,boot

def validate(path,source):
 import hashlib,json,math
 f=path.open('rb')
 def read(fmt):return struct.unpack(fmt,f.read(struct.calcsize(fmt)))
 def integer():return read('<i')[0]
 assert integer()==0x57464331
 bones=[];js=integer()
 for i in range(js):
  name=f.read(f.read(1)[0]).decode()
  parent,x,y,z=read('<ifff')
  assert parent<i and (i==0 or parent>=0)
  bones.append(name)
 assert {'Hips','Spine','Spine2','Neck','Head','LeftEye','RightEye','LeftHand','RightHand','LeftFoot','RightFoot'}<=set(bones)
 count=integer();assert 40000<count<120000
 weights=[0]*js
 data=f.read(52*count)
 for row in struct.iter_unpack('<8fBfBfBfBf',data):
  assert abs(sum(row[9::2])-1)<.00001 and all(math.isfinite(c) for c in row)
  for k in range(8,16,2):weights[row[k]]+=row[k+1]
 for part in ['Head','LeftArm','RightArm','LeftForeArm','RightForeArm','LeftHand','RightHand']:assert weights[bones.index(part)]>25
 faces=integer();assert faces==240000
 idx=struct.unpack('<240000I',f.read(faces*4));assert max(idx)<count
 tex=f.read(integer()); assert not f.read(1) and struct.unpack_from('>II',tex,16)==(4096,4096)
 with source.open('rb') as g:
  g.seek(12);n=struct.unpack('<I',g.read(4))[0];g.read(4);doc=json.loads(g.read(n));g.read(8);base=g.tell()
  def buffer(k):
   view=doc['bufferViews'][k];g.seek(base+view.get('byteOffset',0));return g.read(view['byteLength'])
  assert tex==buffer(doc['images'][doc['textures'][0]['source']]['bufferView'])
  uv=buffer(3)
  for j,(x,y) in enumerate(struct.iter_unpack('<ff',uv)):
   u,v=struct.unpack_from('<ff',data,j*52+24);assert x==u and abs(1-y-v)<1e-6
  assert all(a==idx[j*3] and b==idx[j*3+2] and c==idx[j*3+1] for j,(a,b,c) in enumerate(struct.iter_unpack('<III',buffer(4))))
 return dict(name=path.name,bones=js,vertices=count,triangles=faces//3,diffuseSHA256=hashlib.sha256(tex).hexdigest(),sha256=hashlib.sha256(path.read_bytes()).hexdigest())

if __name__=="__main__":
 import zipfile,sys,json,hashlib
 project=Path(__file__).resolve().parents[1]
 template,source,dest=map(Path,sys.argv[1:4])
 cast=project/'UnityApp/Assets/StreamingAssets/Cast'
 output=project/'Build/WhaleFocus_Data'
 prefix='WhaleFocus_Data/'
 keys=['sharedassets0.assets','sharedassets0.assets.resS','level0']
 checks=[validate(p,source/(p.stem+'.glb')) for p in sorted(cast.glob('*.bytes'))]
 assert {i['name'] for i in checks}=={i+'.bytes' for i in 'ds gpt claude glm kimi qwen gemini grok'.split()}
 with zipfile.ZipFile(template) as old:
  parts=clean(*(old.read(prefix+k) for k in keys))
  replacement=dict(zip([prefix+k for k in keys],parts))
  replacement[prefix+'Managed/Assembly-CSharp.dll']=(output/'Managed/Assembly-CSharp.dll').read_bytes()
  with zipfile.ZipFile(dest,'w',zipfile.ZIP_DEFLATED,compresslevel=4) as z:
   for name in old.namelist():
    if name.endswith(('.bundle','.patch')) or name=='Readme.txt':continue
    z.writestr(name,replacement[name] if name in replacement else old.read(name))
   for p in sorted(cast.glob('*.bytes')):
    z.write(p,prefix+'StreamingAssets/Cast/'+p.name,compress_type=zipfile.ZIP_STORED)
   z.writestr("Source/CastManifest.json",json.dumps(checks,indent=2))
   z.write(dest.with_suffix('.patch'),'Source/WhaleFocus-Cast.patch')
   z.write(dest.with_suffix('.bundle'),'Source/WhaleFocus-Cast.bundle')
   guide=(project/'Tools/CastReadme.txt').read_text(encoding='utf-8-sig')
   base=old.read("Readme.txt").decode('utf-8-sig')
   guide+='\n\n'+base[base.index('桌边模式'):].split('Source 中的补丁')[0]
   z.writestr("Readme.txt",guide.encode("utf-8-sig"))
 with zipfile.ZipFile(dest) as z:
  assert z.testzip() is None
  for name,value in replacement.items():assert z.read(name)==value
  for a in checks:
   assert hashlib.sha256(z.read(prefix+'StreamingAssets/Cast/'+a['name'])).hexdigest()==a['sha256']
  for n in z.namelist():
   if n.startswith(prefix) and n.endswith(('assets','.resS','level0','globalgamemanagers')):
    b=z.read(n)
    assert not any(x in b for x in [b'Teacher_',b'DeepSeek mouth',b'DSCharacter',b'Tripo_',b'Hair_Front',b'mixamorig:'])
  print('Archive verified',len(checks),'characters',dest.stat().st_size,'bytes')
