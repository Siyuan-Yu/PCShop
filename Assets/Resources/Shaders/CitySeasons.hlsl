#ifndef PCSHOP_CITY_SEASONS
#define PCSHOP_CITY_SEASONS
// Zero weights keep indoor and standalone preview materials in their authored palette.
half4 _CitySeason;
TEXTURE2D(_CitySeasonCrowns); SAMPLER(sampler_CitySeasonCrowns);
TEXTURE2D(_CityWinterBoughs); SAMPLER(sampler_CityWinterBoughs);
TEXTURE2D(_CityPlanting); SAMPLER(sampler_CityPlanting);

half3 SeasonGrass(half3 paint, half patch, half shade)
{
    half lum = dot(paint,half3(.28,.60,.12));
    half3 spring = lerp(paint,lum*half3(1.49,1.60,.28),.84) + half3(.045,.049,.001);
    half3 autumn = lum*lerp(half3(1.27,.88,.23),half3(1.91,1.11,.20),patch);
    half3 winter = (lum*.71+.046)*lerp(half3(1.64,1.32,.85),half3(1.44,1.28,.95),patch);
    winter += smoothstep(.61,.87,patch)*shade*.038;
    return paint + (spring-paint)*_CitySeason.x + (paint*half3(.78,1.02,.68)-paint)*_CitySeason.y
        + (autumn-paint)*_CitySeason.z + (winter-paint)*_CitySeason.w;
}

half4 SeasonCrown(half4 paint, half cultivar, half flowering, float2 local, float2 branchUV, float2 dx, float2 dy)
{
    half y = dot(paint.rgb,half3(.27,.61,.12));
    half evergreen = step(.89,cultivar);
    half4 pigment=0;
    // A stable cultivar selects the same painted leaves in colour, shadow and reflection.
    if (_CitySeason.x>0)
    {
        half4 spring=half4(y*half3(1.26,1.53,.26)+.019,paint.a);
        if (flowering>.5)
        {
            spring=SAMPLE_TEXTURE2D_GRAD(_CitySeasonCrowns,sampler_CitySeasonCrowns,local+float2(0,.5),dx,dy);
            half petal=dot(spring.rgb,half3(.30,.59,.11));
            spring.rgb=lerp(spring.rgb,half3(petal*1.35+.10,petal*.84+.062,petal*.89+.055),.54);
        }
        pigment+=half4(spring.rgb*spring.a,spring.a)*_CitySeason.x;
    }
    if (_CitySeason.y>0)
    {
        half4 summer=half4(y*half3(.58,.99,.235),paint.a);
        if(flowering>.5 && cultivar>.385)
            summer=SAMPLE_TEXTURE2D_GRAD(_CitySeasonCrowns,sampler_CitySeasonCrowns,local+.5,dx,dy);
        pigment+=half4(summer.rgb*summer.a,summer.a)*_CitySeason.y;
    }
    if (_CitySeason.z>0)
    {
        half4 autumn=half4(y*half3(.90,.91,.39),paint.a);
        if(evergreen<.5)
        {
            autumn=SAMPLE_TEXTURE2D_GRAD(_CitySeasonCrowns,sampler_CitySeasonCrowns,local+float2(.5*step(.55,cultivar),0),dx,dy);
            autumn.rgb*=half3(.81,.65,.55);
        }
        pigment+=half4(autumn.rgb*autumn.a,autumn.a)*_CitySeason.z;
    }
    if (_CitySeason.w>0)
    {
        half4 cold=half4((y*.69+.009)*half3(.68,.78,.66),paint.a);
        if (evergreen<.5)
        {
            cold=SAMPLE_TEXTURE2D_GRAD(_CityWinterBoughs,sampler_CityWinterBoughs,branchUV,dx,dy);
            cold.rgb*=half3(.54,.52,.50);
            cold.a=saturate(cold.a*1.65);
        }
        pigment+=half4(cold.rgb*cold.a,cold.a)*_CitySeason.w;
    }
    if(dot(_CitySeason,half4(1,1,1,1))>0)
        return half4(pigment.rgb/max(pigment.a,.001),pigment.a);
    return paint;
}

half4 SeasonCrown(half4 paint, half cultivar, half flowering, float2 branchUV)
{
    // Choose mip levels from the continuous coordinates, before folding them into a single tile.
    return SeasonCrown(paint,cultivar,flowering,.5*frac(branchUV*2),branchUV,ddx(branchUV),ddy(branchUV));
}

float2 CrownBoughUV(float2 uv)
{
    float2 cell = floor(uv*2.);
    return .5*(cell + saturate((frac(uv*2.)-float2(.018,.208))/float2(.964,.764)));
}

// Each row of the planting atlas is a season. A pure season samples only one row.
half4 PlantSprite(float2 uv, int column, int row)
{
    float2 local = lerp(.015,.985,saturate(uv));
    return SAMPLE_TEXTURE2D(_CityPlanting,sampler_CityPlanting,(float2(column,3-row)+local)*.25);
}
half4 SeasonalSprite(float2 uv, int column)
{
    half4 sample = 0;
    [unroll] for (int row=0;row<4;row++)
    {
        if (_CitySeason[row]>0)
        {
            half4 ink=PlantSprite(uv,column,row);
            sample+=half4(ink.rgb*ink.a,ink.a)*_CitySeason[row];
        }
    }
    sample.rgb/=max(.001,sample.a);
    return sample;
}
#endif
