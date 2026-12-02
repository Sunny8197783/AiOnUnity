"""Minimal glTF binary reader (numpy): world-space triangles per mesh node with node path and material name."""
import json,struct,numpy as np
CT={5120:np.int8,5121:np.uint8,5122:np.int16,5123:np.uint16,5125:np.uint32,5126:np.float32}
NC={'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4,'MAT4':16}
def load(p):
    b=open(p,'rb').read()
    jl=struct.unpack('<I',b[12:16])[0]; g=json.loads(b[20:20+jl])
    o=20+jl; bl=struct.unpack('<I',b[o:o+4])[0]; bin_=b[o+8:o+8+bl]
    return g,bin_
def acc(g,bin_,i):
    a=g['accessors'][i]; bv=g['bufferViews'][a['bufferView']]
    n=NC[a['type']]; dt=CT[a['componentType']]
    off=bv.get('byteOffset',0)+a.get('byteOffset',0)
    stride=bv.get('byteStride',0); isz=np.dtype(dt).itemsize*n
    if stride and stride!=isz:
        raw=np.frombuffer(bin_,np.uint8,count=stride*(a['count']-1)+isz,offset=off)
        arr=np.lib.stride_tricks.as_strided(raw,(a['count'],isz),(stride,1)).copy().view(dt).reshape(a['count'],n)
    else:
        arr=np.frombuffer(bin_,dt,count=a['count']*n,offset=off).reshape(a['count'],n)
    return arr
def mat_of(n):
    from math import isfinite
    if 'matrix' in n: return np.array(n['matrix'],float).reshape(4,4).T
    T=np.eye(4); t=n.get('translation',[0,0,0]); r=n.get('rotation',[0,0,0,1]); s=n.get('scale',[1,1,1])
    x,y,z,w=r
    R=np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])
    T[:3,:3]=R*np.array(s); T[:3,3]=t; return T
def walk(g):
    """yield (node_index, world_matrix, path_names)"""
    sc=g['scenes'][g.get('scene',0)]
    st=[(i,np.eye(4),[]) for i in sc['nodes']]
    while st:
        i,P,path=st.pop(); n=g['nodes'][i]; M=P@mat_of(n); pth=path+[n.get('name','')]
        yield i,M,pth
        for c in n.get('children',[]): st.append((c,M,pth))
def tris(g,bin_):
    """list of dict(node,path,mesh,prim,mat,V(world Nx3),I(Mx3))"""
    out=[]
    for i,M,pth in walk(g):
        n=g['nodes'][i]
        if 'mesh' not in n: continue
        for pi,pr in enumerate(g['meshes'][n['mesh']]['primitives']):
            V=acc(g,bin_,pr['attributes']['POSITION']).astype(float)
            V=(np.c_[V,np.ones(len(V))]@M.T)[:,:3]
            I=acc(g,bin_,pr['indices']).astype(np.int64).reshape(-1,3) if 'indices' in pr else np.arange(len(V)).reshape(-1,3)
            m=pr.get('material'); mn=g['materials'][m].get('name','') if m is not None else ''
            out.append(dict(node=i,path=pth,mesh=n['mesh'],prim=pi,mat=mn,matIndex=m,V=V,I=I,col='COLOR_0' in pr['attributes'],uv='TEXCOORD_0' in pr['attributes']))
    return out
