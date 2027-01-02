#ifndef SLIME_DEFORMATION_INCLUDED
#define SLIME_DEFORMATION_INCLUDED

// One entry per slime, filled by SlimeWorld.cs. Same layout as SlimeInstance in SlimeWorldData.cs.
// All positions and offsets are in object space, where the slime rests on y = 0 and looks along +Z.
struct SlimeInstance
{
    float4 middle;      // xz: offset at half height, y: height of the body without tips, w: squash (<0) / stretch (>0) of the base
    float4 top;         // xz: offset at full height, y: 1 dense gel while joined with another slime, w: squash / stretch of the tip
    float4 stretch;     // xy: stretch along object XZ, z: airborne 0..1, w: twist in radians
    float4 dent;        // xyz: impact point, w: dent depth
    float4 wave;        // x: ripple amplitude, y: ripple age, z: wobble amplitude, w: wobble phase
    float4 body;        // rgb: colour
    float4 deep;        // rgb: colour
    float4 glow;        // rgb: colour, a: clarity, 0 cloudy foam .. 1 clear gel
    float4 face;        // x: blink, y: mouth open, zw: look direction
    float4 mood;        // x: happy eyes, y: blush, z: 1 if the slime has a face, w: lid tilt, >0 angry, <0 sad
    float4 expression;  // x: mouth curve, 1 smile .. -1 frown, y: eye size, z: drooping lids 0..1, w: 0 unused entry, 1 in use, 2 winking
    float4 tip0;        // xyz: extra offset of the tip on the +X side, w: height where tips begin
    float4 tip1;        // xyz: the same for the -X side
    float4 grabPoint;   // xyz: where a hand holds the gel, w: length of the pull
    float4 grabPull;    // xyz: how far it is pulled out there, w: scale of the slime
    float4 work;        // xyz: axis along which two hands work it, w: >0 pulled apart, <0 pressed together
    float4 lobes;       // x: 0 usual shape .. 1 drawn out to a strand, y: length from the middle of a lobe to the end of its strand, z: radius there, w: sag
    float4 strand;      // xyz: axis of the strand, w: 1 two lobes with a strand between them, 0 one lobe with a loose end along +axis
    float4 contacts[4]; // xyz: direction towards what it presses against, w: distance of the plane from SlimeCenter
    float4 necks;       // radius of the bridge to the neighbour behind each contact, 0: not stuck together
    float4 partners;    // index of that neighbour
    float4 melts;       // 0 only stuck together .. 1 the smaller one of both sinks into the other
    float4 apart;       // distance between the centres of both
    float4 groundInner[2]; // height of the ground at eight places around the foot, from +X towards +Z
    float4 groundOuter[2]; // the same further out
    float4 groundMiddle;   // x: height in the middle, y: above 0 if the ground is not level
};

StructuredBuffer<SlimeInstance> _SlimeInstances;

UNITY_INSTANCING_BUFFER_START(SlimeProps)
    UNITY_DEFINE_INSTANCED_PROP(float, _SlimeIndex)
UNITY_INSTANCING_BUFFER_END(SlimeProps)

#define SLIME_INDEX ((uint)UNITY_ACCESS_INSTANCED_PROP(SlimeProps, _SlimeIndex))

static const float SlimeHeight = 1.15;                    // same as SlimeBody.RestHeight
static const float3 SlimeCenter = float3(0.0, 0.42, 0.0); // same as SlimeBody.RestCenterHeight
static const float SlimeSoftRadius = 0.62;                // same as SlimeBody.SoftRadius

static const float SlimeGroundRing = 0.28;                // same as SlimeGround.InnerRadius, the outer ring has twice of it

struct SlimeColors
{
    half3 body;
    half3 deep;
    half3 glow;
    half clarity;
};

SlimeColors LoadSlimeColors(uint index)
{
    SlimeInstance s = _SlimeInstances[index];
    SlimeColors colors;
    // Without a running simulation, for example in the prefab view, the material decides.
    bool used = s.expression.w > 0.5;
    colors.body = used ? s.body.rgb : _BodyColor.rgb;
    colors.deep = used ? s.deep.rgb : _DeepColor.rgb;
    colors.glow = used ? s.glow.rgb : _GlowColor.rgb;
    colors.clarity = used ? s.glow.a : 1.0;
    return colors;
}

// Offset along the rest normal: idle wobble plus a ring that runs outwards from the last impact.
float SlimeSurfaceOffset(float3 p, SlimeInstance d)
{
    // The phase wraps after 200 pi. Frequencies with two decimals stay continuous across that wrap.
    float phase = d.wave.w;
    float wobble = sin(p.x * 4.1 + p.y * 3.3 + phase * 1.70)
                 + sin(p.z * 4.7 - p.y * 5.2 + phase * 2.30) * 0.7
                 + sin((p.x - p.z) * 6.3 + p.y * 2.1 - phase * 3.10) * 0.4;

    float distanceToImpact = distance(p, d.dent.xyz);
    float front = d.wave.y * 2.6;
    float ring = sin((distanceToImpact - front) * 15.0) * exp(-abs(distanceToImpact - front) * 3.2);

    // The contact edge must not lift off or push through the floor.
    float anchored = smoothstep(0.02, 0.25, p.y);
    return (wobble * d.wave.z + ring * d.wave.x) * anchored;
}

// How far the undisturbed body reaches in a direction. Same formula as SlimeTouch.Reach.
float SlimeReach(float bodyTop, float up)
{
    float vertical = up > 0.0 ? max(bodyTop - SlimeCenter.y, 0.1) : SlimeCenter.y;
    return sqrt(lerp(SlimeSoftRadius * SlimeSoftRadius, vertical * vertical, up * up));
}

// Flattens the body against the plane it shares with its neighbour and lets the displaced gel swell sideways.
float3 PressSlime(float3 p, float4 contact, float bodyTop)
{
    const float softness = 0.07;
    float3 fromCenter = p - SlimeCenter;
    float along = dot(fromCenter, contact.xyz);
    float past = along - contact.w;

    float reach = SlimeReach(bodyTop, contact.y);
    float pressure = saturate((reach - contact.w) / reach) * dot(contact.xyz, contact.xyz);
    float3 sideways = fromCenter - contact.xyz * along;
    sideways.y = max(sideways.y, 0.0);
    p += sideways * (pressure * 0.55 * exp(-past * past * 7.0));

    float eased = saturate((past + softness) / (2.0 * softness));
    float push = past > softness ? past : eased * eased * softness;
    // A little depth stays, so folded parts such as the curl keep a usable normal.
    return p - contact.xyz * (push * 0.97);
}

// Slimes stuck together share a bridge. The side facing the neighbour becomes a disc of radius "neck" on
// the common plane. Both ends arrive there with the same radius and parallel to the connection, so the
// two surfaces continue each other without a crease.
float3 BridgeSlime(float3 p, float4 contact, float neck, inout float merged, inout float hole)
{
    float3 fromCenter = p - SlimeCenter;
    float size = max(length(fromCenter), 1e-3);
    float along = dot(fromCenter, contact.xyz);
    float3 sideways = fromCenter - contact.xyz * along;

    // Radius of the flat face left by PressSlime, or of the cap that is drawn out into a strand.
    float pressed = sqrt(max(SlimeSoftRadius * SlimeSoftRadius - contact.w * contact.w, 0.0)) * 0.9;
    float cap = min(max(neck, pressed), 0.92 * size);
    float inner = sqrt(1.0 - (cap / size) * (cap / size));
    float outer = inner - 0.55;
    float v = saturate((along / size - outer) / (inner - outer)) * saturate(neck * 10.0);
    float eased = v * v * (3.0 - 2.0 * v);
    merged = max(merged, eased);
    sideways *= lerp(1.0, neck / cap, eased);
    // Never past the plane. The middle of the disc is inside the joined body: it stays back and is cut out later,
    // otherwise it would show through the gel as a wall between the two slimes.
    float inside = saturate((along / size - inner) / max(1.0 - inner, 1e-3)) * saturate(neck * 10.0);
    hole = max(hole, inside);
    // The rims overlap a little, otherwise pixels of the background shine through the seam.
    float rim = contact.w + 0.012 * eased;
    along = min(lerp(along, rim, v * v), rim) - inside * inside * 0.2;
    return SlimeCenter + contact.xyz * along + sideways;
}

// The simple shape that slimes take on while they melt into each other: a dome above, below nearly straight walls
// and a flat foot. Returns how far it reaches in a direction and which way its surface faces there.
float SlimeDome(float bodyTop, float3 direction, out float3 away)
{
    float vertical = direction.y > 0.0 ? max(bodyTop - SlimeCenter.y, 0.1) : SlimeCenter.y;
    float2 part = float2(length(direction.xz) / SlimeSoftRadius, abs(direction.y) / vertical);
    float2 square = part * part;
    // Exponent 2 above, 4 below.
    float2 steep = direction.y > 0.0 ? 1.0 : square;
    float sum = dot(square, steep);
    away = normalize(float3(direction.xz * (steep.x / (SlimeSoftRadius * SlimeSoftRadius)), direction.y * steep.y / (vertical * vertical)).xzy);
    return direction.y > 0.0 ? rsqrt(sum) : rsqrt(sqrt(sum));
}

// Roughly the distance to that shape, and the direction away from it.
float SlimeDistance(float3 fromCenter, float bodyTop, out float3 away)
{
    float size = max(length(fromCenter), 1e-4);
    float3 direction = fromCenter / size;
    return size - SlimeDome(bodyTop, direction, away);
}

// How much of the smaller one still looks out of the larger one.
float MeltExposure(float apart, float partnerScale)
{
    float smaller = min(partnerScale, 1.0);
    float larger = max(partnerScale, 1.0);
    return smoothstep(0.0, 1.0, (apart + SlimeSoftRadius * (smaller - larger)) / (1.3 * SlimeSoftRadius * smaller));
}

// While one slime sinks into another, both take on the simple round shape that the other one can calculate too:
// the smaller one completely, the larger one only around the place where they meet.
float3 RoundSlime(float3 p, SlimeInstance d)
{
    float3 fromCenter = p - SlimeCenter;
    float3 direction = fromCenter / max(length(fromCenter), 1e-4);
    float rounded = 0.0;
    float size = 1.0;
    float3 ignored;
    for (int i = 0; i < 4; i++)
    {
        if (d.melts[i] <= 0.0)
            continue;

        float partnerScale = _SlimeInstances[(uint)d.partners[i]].grabPull.w / d.grabPull.w;
        float exposure = MeltExposure(d.apart[i], partnerScale);
        float sinking = smoothstep(1.0, 1.3, partnerScale);
        // Half the angle under which the partner is seen from here.
        float seen = min(atan2(SlimeSoftRadius * min(partnerScale, 1.0), max(d.apart[i], 0.1)), 1.1);
        float around = smoothstep(cos(min(seen * 2.8, PI)), cos(seen * 1.1), dot(direction, d.contacts[i].xyz)) * exposure;
        rounded = max(rounded, d.melts[i] * max(sinking, around));
        size = min(size, lerp(1.0, lerp(0.7, 1.0, exposure), d.melts[i] * sinking));
    }

    return lerp(p, SlimeCenter + direction * (SlimeDome(d.middle.y, direction, ignored) * size), rounded);
}

// Fills the corner between two bodies that reach into each other. Both sides rise by the same amount where they
// meet, so the surfaces run into each other instead of cutting. blend: 1 on that line, 0 away from it.
// seam: direction of the surface there, the same for both.
float3 MeltSlime(float3 p, SlimeInstance d, int i, out float blend, out float3 seam)
{
    SlimeInstance other = _SlimeInstances[(uint)d.partners[i]];
    float partnerScale = other.grabPull.w / d.grabPull.w;
    float3 ownAway, otherAway;
    SlimeDistance(p - SlimeCenter, d.middle.y, ownAway);
    float3 fromOther = (p - SlimeCenter - d.contacts[i].xyz * d.apart[i]) / partnerScale;
    float gap = SlimeDistance(fromOther, other.middle.y, otherAway) * partnerScale;
    float width = 0.42 * min(partnerScale, 1.0);
    float close = saturate(1.0 - abs(gap) / width);
    float fill = close * close * 0.25;
    blend = close * d.melts[i];
    float3 between = ownAway + otherAway;
    float opening = max(length(between), 0.8);
    seam = between / opening;
    // Opposite directions mean a flat contact deep inside. There is no corner to fill.
    float3 rise = seam * (width * fill * d.melts[i] / (opening * 0.5));
    rise.y = max(rise.y, 0.0);
    return p + rise;
}

// Two hands: pulled apart both ends move outwards and the middle becomes a thin neck, pressed together the
// gel swells out between them.
float3 WorkSlime(float3 p, float4 work)
{
    float3 fromCenter = p - SlimeCenter;
    float along = dot(fromCenter, work.xyz);
    float3 sideways = fromCenter - work.xyz * along;
    if (work.w < 0.0)
    {
        float pressed = max(1.0 + work.w * 0.45, 0.3);
        return SlimeCenter + work.xyz * (along * pressed) + sideways * rsqrt(pressed);
    }

    float neck = 1.0 - 0.8 * work.w * exp(-along * along * 12.0);
    float ends = rsqrt(1.0 + 0.5 * work.w);
    along += work.w * 0.6 * along / sqrt(along * along + 0.08);
    return SlimeCenter + work.xyz * along + sideways * (neck * ends);
}

static const float SlimeBall = 0.52;       // radius of a slime that has rounded out to a ball
static const float SlimeHalfSize = 0.7937; // scale of half the volume, cube root of 0.5
static const float SlimeStrandRoot = 0.927; // angle on the ball where the strand begins

// Slime drawn out to a strand: either two balls joined by it, or one ball with a loose end. At the moment of
// tearing both describe the same surface, so nobody sees one slime being replaced by two.
// ball: the same point relative to its own lobe at the size of a whole slime. Colours and bubbles use it.
float3 StrandSlime(float3 rest, SlimeInstance d, out float3 ball)
{
    float3 fromCenter = rest - SlimeCenter;
    float3 axis = d.strand.xyz;
    float along = dot(fromCenter, axis);
    float3 sideways = fromCenter - axis * along;
    float across = length(sideways);
    sideways /= max(across, 1e-5);

    bool two = d.strand.w > 0.5;
    float side = two && along < 0.0 ? -1.0 : 1.0;
    float size = two ? SlimeHalfSize : 1.0;
    float radius = SlimeBall * size;

    // Angle on the ball, measured from the strand, and how far along the strand the point lies.
    float angle, drawn;
    if (two)
    {
        const float middle = 0.5;
        float latitude = atan2(abs(along), across);
        drawn = saturate(1.0 - latitude / middle);
        angle = lerp(SlimeStrandRoot, PI, saturate((latitude - middle) / (HALF_PI - middle)));
    }
    else
    {
        angle = atan2(across, along);
        drawn = saturate(1.0 - angle / SlimeStrandRoot);
        angle = max(angle, SlimeStrandRoot);
    }

    float2 onBall = float2(cos(angle), sin(angle)) * radius;
    if (drawn > 0.0)
    {
        // Leaves the ball without a crease and runs out level, so two strands also meet without one.
        float way = max(d.lobes.y - onBall.x, 0.05);
        float loss = max(onBall.y - d.lobes.z, 0.01);
        float slope = min(onBall.x / onBall.y * way / loss, 3.0);
        float left = 1.0 - drawn;
        onBall.x += way * drawn;
        onBall.y = d.lobes.z + loss * left * left * left * (1.0 + (3.0 - slope) * drawn);
        // A loose end is round.
        float tip = two ? 0.0 : saturate((drawn - 0.88) / 0.12);
        onBall.y *= sqrt(max(1.0 - tip * tip, 0.0));
    }

    float3 inwards = two ? -axis * side : axis;
    float3 lobe = two ? axis * (side * d.lobes.y) : 0.0;
    float3 offset = inwards * onBall.x + sideways * onBall.y;
    // Towards the end of the strand it moves to the middle, so both lobes agree where they meet.
    ball = SlimeCenter + (inwards * (onBall.x * (1.0 - 0.98 * drawn * drawn)) + sideways * onBall.y) / size;
    offset.y -= d.lobes.w * drawn * drawn * (3.0 - 2.0 * drawn);
    return SlimeCenter + lobe + offset;
}

// Height on one ring of ground samples. The curve runs through all of them without a crease.
float SlimeGroundRingHeight(float4 ring[2], float turn)
{
    uint i = (uint)floor(turn);
    float t = frac(turn);
    uint4 at = (i + uint4(7, 0, 1, 2)) & 7;
    float4 h = float4(ring[at.x >> 2][at.x & 3], ring[at.y >> 2][at.y & 3], ring[at.z >> 2][at.z & 3], ring[at.w >> 2][at.w & 3]);
    float curve = h.y + 0.5 * t * (h.z - h.x + t * (2.0 * h.x - 5.0 * h.y + 4.0 * h.z - h.w + t * (3.0 * (h.y - h.z) + h.w - h.x)));
    return clamp(curve, min(h.y, h.z) - 0.03, max(h.y, h.z) + 0.03);
}

// Lets the foot follow rocks, slopes and edges. The shift fades out towards the top, so the slime stays upright.
float3 SettleSlime(float3 p, SlimeInstance d)
{
    if (d.groundMiddle.y < 0.001)
        return p;

    float turn = (atan2(p.z, p.x + 1e-5) / TWO_PI + 1.0) * 8.0;
    float inner = SlimeGroundRingHeight(d.groundInner, turn);
    float outer = SlimeGroundRingHeight(d.groundOuter, turn);
    float middle = d.groundMiddle.x;
    float x = min(length(p.xz) / SlimeGroundRing, 2.0);
    float height = middle * (x - 1.0) * (x - 2.0) * 0.5 + inner * x * (2.0 - x) + outer * x * (x - 1.0) * 0.5;
    height = clamp(height, min(middle, min(inner, outer)), max(middle, max(inner, outer)));
    float top = max(d.middle.y * (1.0 + d.middle.w * 0.5), 0.45);
    // A little deeper than the surface, because the samples miss small dents.
    height = min(height, 0.4 * top) - 0.025 * d.groundMiddle.y;
    float h = saturate(p.y / top);
    return p + float3(0.0, height * (1.0 - h * h), 0.0);
}

// detailed: false leaves out what nobody notices in a shadow.
float3 DeformSlime(float3 p, float3 n, SlimeInstance d, bool detailed, out float4 merged, out float hole)
{
    hole = 0.0;
    merged = 0.0;
    float3 rest = p;
#if !defined(_SLIME_LOW)
    if (detailed)
    {
        p += n * SlimeSurfaceOffset(p, d);

        float3 toImpact = p - d.dent.xyz;
        float3 inwards = normalize(SlimeCenter - d.dent.xyz + float3(0.0, 1e-4, 0.0));
        p += inwards * (d.dent.w * exp(-dot(toImpact, toImpact) * 9.0)) * smoothstep(0.0, 0.2, p.y);
    }
#endif

    float h = saturate(p.y / SlimeHeight);

    // Leaving the floor: tuck the foot in and let the flat underside round out into a drop.
    float airborne = d.stretch.z;
    float foot = (1.0 - h) * (1.0 - h) * (1.0 - h);
    float radiusSqr = dot(p.xz, p.xz);
    p.xz *= 1.0 - airborne * 0.20 * foot;
    p.y -= airborne * 0.13 * saturate(1.0 - radiusSqr * 2.6) * foot;

    // Volume-preserving squash and stretch. The amount varies linearly with height, so y is its integral.
    float amount = lerp(d.middle.w, d.top.w, h);
    float scaleY = max(1.0 + amount, 0.3);
    float belly = 1.0 - amount * 1.1 * h * (1.0 - h);
    p.y *= max(1.0 + lerp(d.middle.w, amount, 0.5), 0.3);
    p.xz *= rsqrt(scaleY) * belly;

    float twistSin, twistCos;
    sincos(d.stretch.w * h * h, twistSin, twistCos);
    p.xz = float2(p.x * twistCos + p.z * twistSin, p.z * twistCos - p.x * twistSin);

    float stretchAmount = length(d.stretch.xy);
    float2 stretchDir = d.stretch.xy / max(stretchAmount, 1e-4);
    float along = dot(p.xz, stretchDir);
    float2 across = p.xz - stretchDir * along;
    p.xz = stretchDir * (along * (1.0 + stretchAmount)) + across * rsqrt(1.0 + stretchAmount);

    // Quadratic curve through base (pinned), middle and top.
    float2 bend = d.middle.xz * (4.0 * h * (1.0 - h)) + d.top.xz * (h * (2.0 * h - 1.0));
    p.xz += bend;
    p.y -= dot(bend, bend) * 0.45 * h;

    // Curl, ears and bobble bend on their own. Same formula as SlimeTips.Locate.
    float tipWeight = smoothstep(d.tip0.w, 1.10, rest.y);
    float3 tip = lerp(d.tip1.xyz, d.tip0.xyz, smoothstep(-0.12, 0.12, rest.x)) * tipWeight;
    p += tip;
    p.y -= dot(tip.xz, tip.xz) * 1.2;

    if (abs(d.work.w) > 0.001)
        p = WorkSlime(p, d.work);

    if (d.lobes.x > 0.001)
    {
        float3 ball;
        p = lerp(p, StrandSlime(rest, d, ball), d.lobes.x);
    }

    bool melting = any(d.melts > 0.0);
    if (melting)
        p = RoundSlime(p, d);

    for (int i = 0; i < 4; i++)
        p = lerp(PressSlime(p, d.contacts[i], d.middle.y), p, d.melts[i]);

    // A hand pulls out a strand with a wide root; the rest of the body follows a little.
    if (d.grabPoint.w > 0.001)
    {
        float3 toGrab = rest - d.grabPoint.xyz;
        float distanceSqr = dot(toGrab, toGrab);
        float held = 0.62 * exp(-distanceSqr * 22.0) + 0.30 * exp(-distanceSqr * 4.0) + 0.08 * h;
        // The foot sticks to the floor, but comes along once the slime hangs in the air.
        p += d.grabPull.xyz * (held * lerp(smoothstep(0.0, 0.22, rest.y), 1.0, airborne));
    }

    if (!detailed)
        return SettleSlime(p, d);

    float bridged[4] = { 0.0, 0.0, 0.0, 0.0 };
    [unroll] for (int k = 0; k < 4; k++)
    {
        if (d.necks[k] > 0.001 && d.melts[k] < 0.999)
        {
            float cut = 0.0;
            float3 joined = BridgeSlime(p, d.contacts[k], d.necks[k], bridged[k], cut);
            p = lerp(joined, p, d.melts[k]);
            bridged[k] *= 1.0 - d.melts[k];
            // Sinking bodies are dense and reach into each other, a hole would only open a gap between them.
            hole = max(hole, d.melts[k] > 0.0 ? 0.0 : cut);
        }
    }

    if (melting)
    {
        [unroll] for (int m = 0; m < 4; m++)
        {
            if (d.melts[m] > 0.0)
            {
                float blend;
                float3 seam;
                p = MeltSlime(p, d, m, blend, seam);
                bridged[m] = max(bridged[m], blend);
            }
        }
    }

    merged = float4(bridged[0], bridged[1], bridged[2], bridged[3]);
    return SettleSlime(p, d);
}

// For shadows and depth, where nobody sees the exact normal.
void ApplySlimeDeformation(uint index, inout float3 positionOS, float3 normalOS, bool detailed)
{
    float4 merged;
    float hole;
    positionOS = DeformSlime(positionOS, normalOS, _SlimeInstances[index], detailed, merged, hole);
}

// partner: slime it is stuck to, share: 0..0.5, how much of its look is mixed in, hole: above 0 inside the joined body
void ApplySlimeDeformation(uint index, inout float3 positionOS, inout float3 normalOS, out uint partner, out float share, out float hole)
{
    SlimeInstance d = _SlimeInstances[index];
    float4 merged, ignored;
    float ignoredHole;
    float3 p = positionOS;
    float3 n = normalOS;
    positionOS = DeformSlime(p, n, d, true, merged, hole);

    // Both looks run into each other around the bridge, half and half where they meet.
    partner = index;
    share = 0.0;
    for (int i = 0; i < 4; i++)
    {
        if (merged[i] > share)
        {
            partner = (uint)d.partners[i];
            share = merged[i];
        }
    }
    share *= 0.5;

#if defined(_SLIME_LOW)
    float amount = lerp(d.middle.w, d.top.w, saturate(p.y / SlimeHeight));
    float scaleY = max(1.0 + amount, 0.3);
    normalOS = normalize(float3(n.x, n.y * rsqrt(scaleY) / scaleY, n.z));
#else
    // Rebuild the normal from two deformed neighbours so highlights slide over every bulge and ripple.
    const float epsilon = 0.012;
    float3 helper = abs(n.y) < 0.9 ? float3(0.0, 1.0, 0.0) : float3(1.0, 0.0, 0.0);
    float3 tangent = normalize(cross(helper, n));
    float3 bitangent = cross(n, tangent);
    float3 pt = DeformSlime(p + tangent * epsilon, n, d, true, ignored, ignoredHole) - positionOS;
    float3 pb = DeformSlime(p + bitangent * epsilon, n, d, true, ignored, ignoredHole) - positionOS;
    normalOS = normalize(cross(pt, pb));

    // Towards the seam both slimes turn to the normal of the bridge itself. It is the same from either side,
    // and the long transition keeps the light from showing a crease.
    for (int k = 0; k < 4; k++)
    {
        float3 across = positionOS - SlimeCenter;
        across -= d.contacts[k].xyz * dot(across, d.contacts[k].xyz);
        float seam = smoothstep(0.05, 0.85, merged[k]) * step(1e-4, dot(across, across)) * (1.0 - d.melts[k]);
        normalOS = normalize(lerp(normalOS, normalize(across + 1e-5), seam));

        // Right at the line where two melting bodies cross, light would break on the hidden part behind it.
        if (d.melts[k] > 0.0)
        {
            float blend;
            float3 level;
            MeltSlime(positionOS, d, k, blend, level);
            normalOS = normalize(lerp(normalOS, level, smoothstep(0.3, 0.75, blend)));
        }
    }
#endif
}

#endif
