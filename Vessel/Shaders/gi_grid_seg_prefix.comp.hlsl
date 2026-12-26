static const uint SEGMENT_SIZE = 1024u;
static const uint STEP_COUNT = 10u;

cbuffer GridUniforms : register(b0, space2) {
    float4 camPos;
    float4 gridOrigin;
    int totalCells;
    int segments;
    int listCapacity;
    int _pad0;
};

RWStructuredBuffer<int> segSums : register(u0, space1);

groupshared int sharedScan[1024];

[numthreads(512, 1, 1)]
void main(uint3 localId : SV_GroupThreadID) {
    uint lid = localId.x;
    uint g0 = lid * 2u;
    uint g1 = g0 + 1u;

    bool in0 = g0 < uint(segments);
    bool in1 = g1 < uint(segments);

    sharedScan[g0] = in0 ? segSums[g0] : 0;
    sharedScan[g1] = in1 ? segSums[g1] : 0;

    GroupMemoryBarrierWithGroupSync();

    for (uint step = 0u; step < STEP_COUNT; step = step + 1u) {
        uint mask = (1u << step) - 1u;
        uint rd = ((lid >> step) << (step + 1u)) + mask;
        uint wr = rd + 1u + (lid & mask);
        if (rd < SEGMENT_SIZE && wr < SEGMENT_SIZE) {
            int neighborVal = sharedScan[rd];
            sharedScan[wr] += neighborVal;
        }
        GroupMemoryBarrierWithGroupSync();
    }

    if (in0) {
        segSums[g0] = sharedScan[g0];
    }
    if (in1) {
        segSums[g1] = sharedScan[g1];
    }
}
