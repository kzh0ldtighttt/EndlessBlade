"""GLB 안 첫 메시에 닫힌 상자 판을 덧붙인다(뚫린 장식 자리의 바닥 등). 블렌더 없이 파일만 고치므로 기존 정점·법선·이름·fileID는 그대로다.
사용: python Tools/BlenderEdit/add_plate.py <in.glb> <out.glb> --sample x,y,z --plate x0,y0,z0,x1,y1,z1 [--plate ...]
좌표는 glTF 로컬(유니티와 y·z 같고 x만 반대). 판의 UV는 sample에 가장 가까운 큰 삼각형 안쪽에 넣어 그 금속 질감을 쓴다. 노드에 변환이 있거나 정점 형식이 다르면 멈춘다."""
import argparse, json, struct
import numpy as np

p = argparse.ArgumentParser()
p.add_argument('src'); p.add_argument('dst')
p.add_argument('--sample', required=True)
p.add_argument('--plate', action='append', required=True)
a = p.parse_args()

raw = open(a.src, 'rb').read()
n = struct.unpack_from('<I', raw, 12)[0]
g = json.loads(raw[20:20 + n])
body = bytearray(raw[28 + n:28 + n + struct.unpack_from('<I', raw, 20 + n)[0]])
for node in g['nodes']:
    if 'mesh' in node:
        assert not any(k in node for k in ('matrix', 'rotation', 'scale', 'translation')), f'노드 변환 있음: {node}'
prim = g['meshes'][0]['primitives'][0]
TYPES = {5121: 'u1', 5123: '<u2', 5125: '<u4', 5126: '<f4'}
WIDTH = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4}

def read(i):
    c = g['accessors'][i]; v = g['bufferViews'][c['bufferView']]
    w = WIDTH[c['type']]; t = np.dtype(TYPES[c['componentType']])
    start = v.get('byteOffset', 0) + c.get('byteOffset', 0); stride = v.get('byteStride', w * t.itemsize)
    return np.array([np.frombuffer(body, t, w, start + k * stride) for k in range(c['count'])])

def store(i, data, target):
    c = g['accessors'][i]
    while len(body) % 4: body.append(0)
    g['bufferViews'].append({'buffer': 0, 'byteOffset': len(body), 'byteLength': data.nbytes, 'target': target})
    body.extend(data.tobytes())
    c.update(bufferView=len(g['bufferViews']) - 1, byteOffset=0, count=len(data))
    if 'min' in c: c['min'] = data.min(0).tolist(); c['max'] = data.max(0).tolist()

at = prim['attributes']
assert set(at) <= {'POSITION', 'NORMAL', 'TEXCOORD_0', 'TANGENT'}, at
pos, nor, uv = read(at['POSITION']), read(at['NORMAL']), read(at['TEXCOORD_0'])
idx = read(prim['indices']).reshape(-1).astype('<u4')
tri = idx.reshape(-1, 3)
e = pos[tri]
area = np.linalg.norm(np.cross(e[:, 1] - e[:, 0], e[:, 2] - e[:, 0]), axis=1) / 2
near = np.linalg.norm(e.mean(1) - np.array([float(x) for x in a.sample.split(',')]), axis=1)
pick = tri[np.argmax(area / (near + 0.03) ** 2)]
q = uv[pick]                                      # 삼각형 세 변의 가운데 점 → 안쪽 평행사변형
o, du, dv = (q[0] + q[1]) / 2, (q[2] - q[1]) / 2 * .8, (q[2] - q[0]) / 2 * .8
o = q.mean(0) - (du + dv) / 4
P, N, T, I = [], [], [], []
for s in a.plate:
    v = np.array([float(x) for x in s.split(',')]); lo, hi = np.minimum(v[:3], v[3:]), np.maximum(v[:3], v[3:])
    for ax in range(3):
        u, w = (ax + 1) % 3, (ax + 2) % 3
        for sign in (0, 1):
            base = len(pos) + len(P); nn = np.zeros(3); nn[ax] = 1 if sign else -1
            for cu, cw in ((0, 0), (1, 0), (1, 1), (0, 1)):
                c = np.zeros(3); c[ax] = (lo, hi)[sign][ax]; c[u] = (lo, hi)[cu][u]; c[w] = (lo, hi)[cw][w]
                P.append(c); N.append(nn); T.append(o + du * cu / 2 + dv * cw / 2)
            I += [base + k for k in ((0, 1, 2, 0, 2, 3) if sign else (0, 2, 1, 0, 3, 2))]
store(at['POSITION'], np.vstack([pos, P]).astype('<f4'), 34962)
store(at['NORMAL'], np.vstack([nor, N]).astype('<f4'), 34962)
store(at['TEXCOORD_0'], np.vstack([uv, T]).astype('<f4'), 34962)
if 'TANGENT' in at:
    t = read(at['TANGENT'])
    side = np.cross(np.array(N), [0.3, 1, 0.2]); side /= np.linalg.norm(side, axis=1)[:, None]
    store(at['TANGENT'], np.vstack([t, np.hstack([side, np.ones((len(N), 1))])]).astype('<f4'), 34962)
g['accessors'][prim['indices']]['componentType'] = 5125
store(prim['indices'], np.concatenate([idx, I]).astype('<u4').reshape(-1, 1), 34963)
while len(body) % 4: body.append(0)
g['buffers'][0]['byteLength'] = len(body)
j = json.dumps(g, ensure_ascii=False, separators=(',', ':')).encode(); j += b' ' * (-len(j) % 4)
with open(a.dst, 'wb') as f:
    f.write(struct.pack('<III', 0x46546C67, 2, 28 + len(j) + len(body)))
    f.write(struct.pack('<II', len(j), 0x4E4F534A) + j + struct.pack('<II', len(body), 0x004E4942) + body)
print('triangles', len(idx) // 3, '->', (len(idx) + len(I)) // 3, 'sample uv', q.mean(0))
