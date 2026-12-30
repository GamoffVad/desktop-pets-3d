// The same vertex data as Feast.hlsl, exposed as typed buffers on D3D 10.
// Cards have a 108-byte record and use scalar fetches. Other records are 16-byte aligned.
Vert ReadVert(uint index)
{
    uint i = 3 * index;
    float4 a = Verts[i], b = Verts[i+1], c = Verts[i+2];
    Vert v;
    v.P = a.xyz; v.N = float3(a.w, b.xy); v.T = float4(b.zw, c.xy); v.UV = c.zw;
    return v;
}
Inst ReadInst(uint index)
{
    uint i = 4 * index;
    Inst v;
    v.A = Insts[i]; v.B = Insts[i+1]; v.C = Insts[i+2]; v.E = Insts[i+3];
    return v;
}
Branch ReadBranch(uint index)
{
    uint i = 2 * index;
    float4 a = Branches[i], b = Branches[i+1];
    Branch v;
    v.P = a.xyz; v.Az = a.w; v.El = b.x; v.L = b.y; v.U = b.z; v.V = b.w;
    return v;
}
Card ReadCard(uint index)
{
    uint i = 27 * index;
    Card v;
    v.P = float3(Cards[i], Cards[i+1], Cards[i+2]); v.Branch = Cards[i+3];
    v.D = float3(Cards[i+4], Cards[i+5], Cards[i+6]); v.Wide = Cards[i+7]; v.Seed = Cards[i+8];
    [unroll] for (int j = 0; j < 9; ++j) { v.A[j] = Cards[i+9+j]; v.B[j] = Cards[i+18+j]; }
    return v;
}
Lump ReadLump(uint index)
{
    uint i = 5 * index;
    float4 a = Lumps[i], b = Lumps[i+1], c = Lumps[i+2], d = Lumps[i+3], e = Lumps[i+4];
    Lump v;
    v.P = a.xyz; v.Branch = a.w; v.Size = b.x; v.Turn = b.y; v.Seed = b.z; v.Z = b.w;
    [unroll] for (int j = 0; j < 4; ++j) { v.A[j] = c[j]; v.A[j+4] = d[j]; }
    v.A[8] = e.x; v.Rest = e.yzw;
    return v;
}
Spark ReadSpark(uint index)
{
    float4 a = Sparks[index];
    Spark v;
    v.Birth = a.x; v.Life = a.y; v.Size = a.z; v.Seed = a.w;
    return v;
}
