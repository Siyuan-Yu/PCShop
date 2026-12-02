#ifndef PCSHOP_OUTDOOR_DISTRICT_INCLUDED
#define PCSHOP_OUTDOOR_DISTRICT_INCLUDED

float4 _OutskirtsFrame;
float4 _OutskirtsMainland;
float4 _OutskirtsCircuit;
float4 _OutdoorDistrictFade;
half _DistrictDaylight, _DistrictLandscape;

// World-space bounds keep two districts visible in one camera independent.
float OutdoorDistrictWeight(float2 world)
{
    if (_OutdoorDistrictFade.z < .5) return _DistrictLandscape;

    float2 offset = world - _OutskirtsFrame.xy;
    float2 along = _OutskirtsFrame.zw;
    float2 local = float2(dot(offset, along), dot(offset, float2(-along.y, along.x)));
    float2 mainland = local - clamp(local, _OutskirtsMainland.xy, _OutskirtsMainland.zw);
    float2 circuit = world - clamp(world, _OutskirtsCircuit.xy, _OutskirtsCircuit.zw);
    float distanceToOutskirts = sqrt(min(dot(mainland, mainland), dot(circuit, circuit)));
    return smoothstep(_OutdoorDistrictFade.x, _OutdoorDistrictFade.y, distanceToOutskirts);
}

half OutdoorDistrictDaylight(half district, half night)
{
    return _OutdoorDistrictFade.z < .5 ? _DistrictDaylight : district * (1 - night);
}

// Scene lighting is shared. Only surfaces in the outskirts receive this extra warmth.
half3 OutskirtsPigment(half district, half night)
{
    if (_OutdoorDistrictFade.z < .5) return half3(1, 1, 1);
    return lerp(half3(1, 1, 1), half3(1.07, 1.0, .78), (1 - district) * (1 - night));
}

#endif
