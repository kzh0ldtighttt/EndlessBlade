"""메시 1개·프리미티브 1개 GLB를 읽고, 이름·재질·이미지를 그대로 둔 채 정점·인덱스만 바꿔 쓰는 도우미(numpy만 필요). clean_blades.py가 쓴다."""
import json,struct,io,numpy as np
CT={5121:'<u1',5123:'<u2',5125:'<u4',5126:'<f4'};W={'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4}
class Glb:
    """GLB 한 개(메시 1·프리미티브 1). JSON(이름·재질)과 이미지 바이트는 그대로 두고 정점·인덱스만 바꿔 쓴다."""
    def __init__(s,path):
        b=open(path,'rb').read();n=struct.unpack_from('<I',b,12)[0];s.j=json.loads(b[20:20+n]);s.body=b[28+n:]
        assert len(s.j['meshes'])==1 and len(s.j['meshes'][0]['primitives'])==1
        s.p=s.j['meshes'][0]['primitives'][0];A=s.p['attributes']
        s.pos,s.uv,s.nrm=[s.read(A[k]).astype(float) for k in('POSITION','TEXCOORD_0','NORMAL')];s.tri=s.read(s.p['indices']).astype(int).reshape(-1,3)
    def view(s,i):
        v=s.j['bufferViews'][i];o=v.get('byteOffset',0);return s.body[o:o+v['byteLength']]
    def read(s,i):
        a=s.j['accessors'][i];v=s.j['bufferViews'][a['bufferView']];w=W[a['type']];t=np.dtype(CT[a['componentType']]);z=t.itemsize*w
        assert v.get('byteStride',z)==z
        return np.frombuffer(s.body,t,a['count']*w,v.get('byteOffset',0)+a.get('byteOffset',0)).reshape(-1,w)
    def image(s,i): return s.view(s.j['images'][i]['bufferView'])
    def tex(s,kind):
        m=s.j['materials'][0];t=m['normalTexture'] if kind=='normal' else m['pbrMetallicRoughness']['baseColorTexture'];return s.j['textures'][t['index']]['source']
    def save(s,path,images={}):
        """images: {이미지 번호: 새 PNG 바이트}"""
        A=s.p['attributes'];assert len(s.pos)<65535
        new={A['POSITION']:(s.pos,'<f4'),A['TEXCOORD_0']:(s.uv,'<f4'),A['NORMAL']:(s.nrm,'<f4'),s.p['indices']:(s.tri.reshape(-1,1),'<u2')}
        assert set(new)==set(range(len(s.j['accessors'])))
        j=json.loads(json.dumps(s.j));chunks=[];views=[];off=0
        def add(data,extra):
            nonlocal off;views.append({**extra,'buffer':0,'byteOffset':off,'byteLength':len(data)});pad=data+b'\0'*(-len(data)%4);chunks.append(pad);off+=len(pad);return len(views)-1
        for i in range(len(j['accessors'])):
            a=j['accessors'][i];arr,t=new[i];old=s.j['bufferViews'][a['bufferView']];data=np.ascontiguousarray(arr.astype(t))
            a['bufferView']=add(data.tobytes(),{k:v for k,v in old.items() if k in('target','name')});a.pop('byteOffset',None);a['count']=len(arr);a['componentType']=5123 if t=='<u2' else 5126
            if 'min' in a:a['min']=[float(x) for x in data.min(0)];a['max']=[float(x) for x in data.max(0)]
        for i,m in enumerate(j['images']): m['bufferView']=add(images.get(i,s.image(i)),{})
        j['bufferViews']=views;body=b''.join(chunks);j['buffers'][0]['byteLength']=len(body)
        t=json.dumps(j,separators=(',',':'),ensure_ascii=False).encode();t+=b' '*(-len(t)%4)
        open(path,'wb').write(struct.pack('<III',0x46546C67,2,28+len(t)+len(body))+struct.pack('<I',len(t))+b'JSON'+t+struct.pack('<I',len(body))+b'BIN\0'+body)
def weld(pos,eps=1e-6):
    _,inv=np.unique(np.round(pos/eps).astype(np.int64),axis=0,return_inverse=True);return inv.reshape(-1)
