"""Build Direct3D shader bytecode once, without any D3DCompiler on the target machine."""
import ctypes as c
from pathlib import Path
import re
import struct
import sys

source = Path(__file__).resolve().parents[1] / 'Dvadtsatka'
pv = c.c_void_p
pblob = c.POINTER(pv)
word = c.c_uint32
method = c.WINFUNCTYPE
compile_d3d = c.WinDLL('d3dcompiler_47.dll').D3DCompile
compile_d3d.argtypes = [pv, c.c_size_t, c.c_char_p, pv, pv, c.c_char_p, c.c_char_p, word, word, pblob, pblob]
compile_d3d.restype = c.c_long


def read_blob(blob):
    if not blob:
        return b''
    vtbl = c.cast(blob, c.POINTER(pblob)).contents
    try:
        pointer = method(pv, pv)(vtbl[3])(blob)
        length = method(c.c_size_t, pv)(vtbl[4])(blob)
        return c.string_at(pointer, length)
    finally:
        method(word, pv)(vtbl[2])(blob)


def build(text, name, entry, profile):
    data = text.encode('ascii')
    binary, log = pv(), pv()
    hr = compile_d3d(data, len(data), name.encode(), None, None, entry.encode(),
                     profile.encode(), 1 << 15, 0, c.byref(binary), c.byref(log))
    result, info = read_blob(binary), read_blob(log)
    if hr < 0:
        raise RuntimeError(f'{name} {entry} {profile}: ' + info.rstrip(b'\0').decode(errors='replace'))
    if result[:4] != b'DXBC':
        raise ValueError('Missing shader bytecode')
    return result


def feature10(text):
    text = text.replace('StructuredBuffer<Card>', 'Buffer<float>')
    text = re.sub(r'StructuredBuffer<\w+>', 'Buffer<float4>', text)
    for kind, buffer in [('Vert', 'Verts'), ('Inst', 'Insts'), ('Card', 'Cards'), ('Branch', 'Branches'),
                         ('Lump', 'Lumps'), ('Spark', 'Sparks')]:
        text = re.sub(r'\b' + buffer + r'\[([^\]]+)\]', r'Read' + kind + r'(\1)', text)
    functions = (Path(__file__).parent / 'Shared/TypedBuffers.hlsli').read_text(encoding='ascii')
    text = text.replace('float4 Clip(', functions + '\nfloat4 Clip(')
    # FL10 snow uses one sample. Keep the same alpha-to-dither test for
    # needles and drop the SM5 sample mask and variable MSAA sample index.
    text = text.replace('uint M : SV_Coverage;', '').replace('o.M = (1u << m) - 1u;', '')
    text = re.sub(r'Texture2DMS<float4> Many8 .*?float4 PSBright\(',
                  'float4 PSResolve(QOut i) : SV_Target { return Src.Sample(Lin, i.UV); }\nfloat4 PSBright(',
                  text, flags=re.DOTALL)
    return text


def pack():
    output = bytearray()
    shaders = {}
    for stem, dependencies in [('Robot', []), ('Navigator', ['Robot']),
                               ('Rover', ['Robot', 'Navigator']), ('Guest', ['Robot', 'Navigator']), ('Feast', [])]:
        files = [(source / (n + '.hlsl')).read_text(encoding='utf-8-sig') for n in dependencies + [stem]]
        name = 'Feast' if stem == 'Feast' else 'Pet'
        for level in ('5_0', '4_0'):
            code = '\n'.join(files)
            if level == '4_0' and stem == 'Feast':
                code = feature10(code)
            for entry in sorted(set(re.findall(r'\b([PV]S\w*)\(', files[-1]))):
                key = f'{name}.{entry}.{level}'
                if key in shaders:
                    raise ValueError(f'Duplicate entry {key}')
                shaders[key] = build(code, stem + '.hlsl', entry, entry[:2].lower() + '_' + level)
    for name, blob in shaders.items():
        key = name.encode('ascii')
        output += struct.pack('<B', len(key)) + key + struct.pack('<i', len(blob)) + blob
    print(f'{len(shaders)} shaders / {len(output)} bytes')
    return output


if __name__ == '__main__':
    dest = Path(sys.argv[1])
    dest.parent.mkdir(parents=True, exist_ok=True)
    dest.write_bytes(pack())
