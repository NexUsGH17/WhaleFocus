import bpy,math,os,sys
from mathutils import Vector
from math import sin,cos,pi,sqrt
base=os.path.abspath(sys.argv[sys.argv.index('--')+1])
os.makedirs(base,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.unit_settings.system='METRIC'
mats=[]
def material(name,color,metal=0,rough=.34):
 m=bpy.data.materials.new(name)
 m.use_nodes=True
 c=tuple((int(color[i:i+2],16)/255)**2.2 for i in (0,2,4))+(1,)
 m.diffuse_color=c
 bs=m.node_tree.nodes.get('Principled BSDF')
 bs.inputs['Base Color'].default_value=c
 bs.inputs['Metallic'].default_value=metal
 bs.inputs['Roughness'].default_value=rough
 mats.append(m)
 return len(mats)-1
blue=material('Dusk blue','446cbe',.08)
light=material('Surf','65c8e6',.12)
navy=material('Indigo ribbon','233568')
belly=material('Pearl','fff6dd',.05)
gold=material('Brushed gold','ffc263',.61,.245)
pink=material('Rose','ff9a96')
eye=material('Ink','131938',.08,.18)
white=material('Glint','ffffff',.06)
scale=.01
verts=[]; faces=[]; mi=[]; weights=[]; blink=[]
def vertex(p,bone,close=None):
 verts.append(tuple(v*scale for v in p))
 weights.append(bone if isinstance(bone,dict) else {bone:1})
 blink.append(tuple(v*scale for v in (p if close is None else close)))
def face(indices,mat):
 faces.append(indices);mi.append(mat)
def oval(center,r,mat,angle=0,bone='Pin',lid=False,n=20,k=12):
 x,y,z=center
 rx,ry,rz=r
 start=len(verts)
 for a in range(k+1):
  th=pi*a/k
  for i in range(n if a not in (0,k) else 1):
   u=rx*cos(2*pi*i/n)*sin(th);v=ry*sin(2*pi*i/n)*sin(th);w=rz*cos(th)
   p=(x+u*cos(angle)-w*sin(angle),y+v,z+w*cos(angle)+u*sin(angle))
   close=None
   if lid:
    close=(p[0],p[1]+(.16 if mat==white else 0),.49+.048*(p[2]-.49)-.065*(u/.19)**2)
   vertex(p,bone,close)
 def at(a,i):
  if a==0:return start
  if a==k:return start+1+(k-1)*n
  return start+1+(a-1)*n+i%n
 for a in range(k):
  for i in range(n):
   ids=[at(a,i),at(a+1,i),at(a+1,i+1),at(a,i+1)]
   face(list(dict.fromkeys(ids)),mat)
def tube(points,r,mat,bone='Pin',s=9,loop=False):
 p=[Vector(v) for v in points];start=len(verts)
 for j,v in enumerate(p):
  tangent=(p[(j+1)%len(p)]-p[j-1]) if loop else p[min(j+1,len(p)-1)]-p[max(j-1,0)]
  a=tangent.cross(Vector((0,1,0))).normalized()
  b=tangent.normalized().cross(a)
  for i in range(s):vertex(v+r*(a*cos(i*2*pi/s)+b*sin(i*2*pi/s)),bone)
 for j in range(len(p) if loop else len(p)-1):
  for i in range(s):
   a=start+j*s;b=start+((j+1)%len(p))*s;u=(i+1)%s
   face([a+i,a+u,b+u,b+i],mat)
 if not loop:
  face(list(reversed(range(start,start+s))),mat)
  face(list(range(len(verts)-s,len(verts))),mat)
def star(x,y,z,r,mat,bone='Pin',points=4):
 start=len(verts)
 vertex((x,y-r*.26,z),bone)
 for i in range(points*2):
  t=i*pi/points
  rr=r*(.448 if i%2 else 1)
  vertex((x+rr*cos(t),y,z+rr*sin(t)),bone)
 vertex((x,y+.054,z),bone)
 for i in range(points*2):
  a=start+1+i;b=start+1+(i+1)%(points*2)
  face([start,a,b],mat);face([start+1+points*2,b,a],mat)
# Blue enamel shell. The underside follows the same rings with a contrasting glaze.
oval((-.64,-.85,.29),(2.51,.89,1.61),blue,n=40,k=22)
oval((-.73,-.924,-.46),(2.294,.877,.922),belly,n=40,k=18)
# Curved, tapered tail stem with a smooth two-bone transition.
n=20;steps=18;start=len(verts)
for j in range(steps+1):
 t=j/steps;x=1.04+1.52*t;z=.15+.25*t+.95*t*t;radius=.59*(1-t)**2+.235
 mix=min(1,max(0,(t-.22)/.57))
 tangent=math.atan2(.25+1.9*t,1.52)
 for i in range(n):
  a=2*pi*i/n;u=radius*sin(a)
  vertex((x-u*sin(tangent),-.81+.69*radius*cos(a),z+u*cos(tangent)),{'Pin':1-mix,'Tail':mix})
for j in range(steps):
 for i in range(n):
  a=start+j*n+i;b=start+j*n+(i+1)%n
  face([a,b,b+n,a+n],blue)
oval((2.32,-.825,1.64),(.83,.27,.342),blue,-.93,'Tail')
oval((3.105,-.844,1.50),(.88,.29,.388),blue,.53,'Tail')
oval((2.93,-1.10,1.47),(.32,.046,.085),light,.53,'Tail')
# Pectoral fins and embroidered face.
oval((.938,-1.429,-.41),(.968,.335,.432),blue,-.52,'Fin')
oval((1.135,-1.722,-.51),(.39,.05,.093),light,-.57,'Fin')
oval((-2.73,-.92,-.55),(.65,.244,.274),blue,.75,'Pin')
for x,y in [(-1.97,-1.598),(-.32,-1.74)]:
 oval((x,y,.49),(.19,.106,.235),eye,lid=True)
 oval((x-.053,y-.089,.564),(.061,.033,.067),white,lid=True,n=12,k=8)
 oval((x+.055,y-.102,.417),(.028,.018,.028),light,lid=True,n=10,k=6)
oval((-2.375,-1.501,.082),(.28,.085,.102),pink)
oval((.14,-1.694,.084),(.264,.063,.101),pink)
tube([(-1.422+.54*i/14,-1.799,.115+.104*((i-7)/7)**2) for i in range(15)],.035,eye)
for x,z,r in [(.59,1.07,.236),(.99,.79,.117),(.272,1.39,.101)]:
 star(x,-1.597 if x<.75 else -1.494,z,r,gold)
# Bow and suspended compass star.
for side in [-1,1]:
 oval((-1.40+side*.411,-.86,1.893),(.61,.257,.311),navy,.39*side)
 oval((-1.40+side*.474,-1.074,1.93),(.265,.064,.073),light,.39*side)
oval((-1.40,-1.054,1.813),(.258,.216,.244),gold)
for i in range(2):
 tube([(.29+.165*cos(j*pi/12),-.853,-1.26-i*.298+.216*sin(j*pi/12)) for j in range(24)],.041,gold,'Charm',8,True)
star(.29,-.855,-2.178,.552,gold,'Charm')
oval((.29,-1.001,-2.178),(.145,.082,.145),light,0,'Charm')
# Back clip with a flat mounting face centred on the origin.
oval((-.46,-.179,.18),(2.42,.15,.304),gold,0,n=24)
tube([(-2.45,-.024,.14),(1.19,-.024,.14),(1.43,-.055,.19)],.061,navy)
mesh=bpy.data.meshes.new('Tidepin')
mesh.from_pydata(verts,[],faces);mesh.update()
ob=bpy.data.objects.new('Tidepin',mesh);scene.collection.objects.link(ob)
for m in mats:mesh.materials.append(m)
for p,index in zip(mesh.polygons,mi):p.material_index=index;p.use_smooth=len(p.vertices)==4
ob.shape_key_add(name='Basis')
key=ob.shape_key_add(name='Blink')
key.value=0
key.slider_min=0
key.slider_max=1
for v,c in zip(key.data,blink):v.co=c
arm=bpy.data.armatures.new('Tidepin_Rig')
rig=bpy.data.objects.new('Tidepin_Rig',arm);scene.collection.objects.link(rig)
bpy.context.view_layer.objects.active=rig;rig.select_set(True)
bpy.ops.object.mode_set(mode='EDIT')
for name,p,q in [('Pin',(0,0,0),(0,0,1)),('Tail',(1.48,-.81,.37),(2.56,-.81,1.35)),('Fin',(.32,-1.39,-.08),(1.59,-1.42,-.91)),('Charm',(.29,-.85,-1.065),(.29,-.85,-2.22))]:
 bone=arm.edit_bones.new(name);bone.head=Vector(p)*scale;bone.tail=Vector(q)*scale
 if name!='Pin':bone.parent=arm.edit_bones['Pin']
bpy.ops.object.mode_set(mode='OBJECT')
for name in ['Pin','Tail','Fin','Charm']:
 group=ob.vertex_groups.new(name=name)
 for i,wt in enumerate(weights):
  if wt.get(name,0)>0:group.add([i],wt[name],'REPLACE')
ob.parent=rig
mod=ob.modifiers.new('Deform','ARMATURE');mod.object=rig
ob.select_set(True)
bpy.ops.export_scene.fbx(filepath=base+'/Tidepin.fbx',use_selection=True,object_types={'ARMATURE','MESH'},apply_scale_options='FBX_SCALE_UNITS',add_leaf_bones=False,bake_anim=False,use_mesh_modifiers=False,axis_forward='-Z',axis_up='Y')
bpy.ops.wm.save_as_mainfile(filepath=base+'/Tidepin.blend')
# Reimport the actual FBX, then render it on a neutral stage for inspection.
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=base+'/Tidepin.fbx',use_anim=False)
scene=bpy.context.scene
ob=next(o for o in scene.objects if o.type=='MESH')
rig=next(o for o in scene.objects if o.type=='ARMATURE')
assert ob.data.shape_keys and 'Blink' in ob.data.shape_keys.key_blocks
assert len(rig.data.bones)==4 and all(abs(sum(g.weight for g in v.groups)-1)<.001 for v in ob.data.vertices)
assert .06<max(ob.dimensions)<.095
print('RIG CHECK',len(ob.data.vertices),list(rig.data.bones.keys()),ob.dimensions)
scene.world=bpy.data.worlds.new('Studio');scene.world.color=(.31,.38,.51)
scene.render.engine='CYCLES';scene.cycles.samples=12;scene.cycles.use_denoising=True
scene.render.resolution_x=900;scene.render.resolution_y=660;scene.render.resolution_percentage=100
scene.view_settings.view_transform='AgX'
def aim(o,p):
 o.location=p;o.rotation_euler=(Vector((.002,-.01,-.002))-o.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.object.camera_add()
scene.camera=cam=bpy.context.object
cam.data.type='ORTHO';cam.data.ortho_scale=.092;cam.data.clip_start=.0001
for pos,power,color in [((-.047,-.063,.11),.39,(1,.82,.64)),((.083,-.062,.021),.18,(.56,.77,1)),((-.042,.04,.053),.53,(.49,.81,1))]:
 bpy.ops.object.light_add(type='AREA')
 l=bpy.context.object;aim(l,pos);l.data.energy=power;l.data.color=color;l.data.shape='DISK';l.data.size=.08
bpy.ops.mesh.primitive_plane_add(size=2,location=(0,.042,0),rotation=(pi/2,0,0))
stage=bpy.context.object
m=bpy.data.materials.new('Backdrop');m.diffuse_color=(.055,.087,.19,1);m.use_nodes=True
m.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value=(.054,.091,.172,1)
stage.data.materials.append(m)
for name,loc in [('Tidepin',(.025,-.25,.044)),('Blink',(-.043,-.24,.009))]:
 print('KEYS BEFORE',[(k.name,k.value,k.slider_min,k.slider_max) for k in ob.data.shape_keys.key_blocks])
 ob.data.shape_keys.key_blocks['Blink'].value=0
 ob.show_only_shape_key=False
 if name=='Blink':
  ob.data.shape_keys.key_blocks['Blink'].value=1
  rig.pose.bones['Tail'].rotation_mode='XYZ';rig.pose.bones['Tail'].rotation_euler.z=.12
 bpy.context.view_layer.update()
 print('BLINK',name,ob.data.shape_keys.key_blocks['Blink'].value)
 aim(cam,loc)
 scene.render.filepath=base+'/'+name+'.png'
 bpy.ops.render.render(write_still=True)
