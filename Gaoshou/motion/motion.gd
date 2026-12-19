extends RefCounted
## A scrub-safe sampler. Times are relative to the start of the preview,
## including a short lead-in. Markers are contacts, not combat callbacks.

enum Clip { IDLE, JAB, CROSS, COMBO, GUARD, HURT, AOE, SMG, DEATH, SHOP, REST }
const PERIOD := 2.268
const HURT_CONTACT := 0.14
const HURT_PEAK := HURT_CONTACT + 0.22
const RECOVERED := 0.75
const LOWER := RECOVERED + 0.8
const DRAW := 0.30
const REACH := 0.21
const CUT_R := DRAW + 2.5 / 24.0
const CUT := 0.270
const CUT_L := CUT_R + CUT
const SWEEP_HOLD := 0.350
const RAISE := 0.12
const AIM := DRAW + 0.132
const SHOT := 0.13
const FIRE := AIM + 0.08
const HOLSTER := 1.53
const HITS := [
	[], [0.43], [0.43], [0.43, 0.69, 0.95, 1.21], [], [HURT_CONTACT],
	[CUT_R + 0.135, CUT_L + 0.135],
	[FIRE, FIRE + SHOT, FIRE + 2 * SHOT, FIRE + 3 * SHOT, FIRE + 4 * SHOT, FIRE + 5 * SHOT],
	[], [], [],
]


static func cut_start(index: int) -> float:
	return CUT_R + CUT * index + RAISE * floori(index / 2.0)


static func landing(cuts: int) -> float:
	return cut_start(cuts - 1) + CUT


static func put_away(cuts: int, hold := SWEEP_HOLD) -> float:
	return landing(cuts) + hold + (0.32 if cuts % 2 else 0.54)


static func duration(clip: int, cuts := 2) -> float:
	if clip == Clip.AOE:
		return put_away(cuts) + 0.434
	return PERIOD * 2.0 if clip in [Clip.SHOP, Clip.REST] else PERIOD


static func aim(t: float, holster := HOLSTER) -> float:
	return smoothstep(DRAW, AIM, t) - smoothstep(holster, holster + 0.34, t)


static func gun_shock(t: float, hits: Array = HITS[Clip.SMG]) -> Vector2:
	# The shoulder absorbs the kick after the muzzle rises.
	var shock := Vector2.ZERO
	for i in hits.size():
		var dt: float = t - hits[i]
		shock[i % 2] += smoothstep(0.012, 0.058, dt) - smoothstep(0.058, 0.205, dt)
	return shock


static func recoil(t: float) -> float:
	var push := clampf((t - HURT_CONTACT) / (HURT_PEAK - HURT_CONTACT), 0.0, 1.0)
	return 1.0 - (1.0 - push) ** 3 - smoothstep(HURT_PEAK, RECOVERED, t)


static func sample(clip: int, t: float, shots: Array = HITS[Clip.SMG], holster := HOLSTER) -> Vector4:
	if clip == Clip.GUARD:
		return Vector4(1, 0, 0, 0)
	if clip == Clip.HURT:
		var block := smoothstep(0.01, HURT_CONTACT, t) - smoothstep(LOWER, LOWER + 0.70, t)
		var trail := (recoil(t - 0.075) - recoil(t)) * (1.0 - smoothstep(RECOVERED - 0.1, RECOVERED, t))
		return Vector4(block, 0, 0, trail)
	if clip == Clip.AOE:
		return Vector4.ZERO
	if clip == Clip.SMG:
		var trail := aim(t - 0.10, holster) - aim(t, holster)
		return Vector4(0, 0, 0, 0.4 * trail + 0.13 * gun_shock(t - 0.06, shots).length())
	var hits: Array = HITS[clip]
	if hits.is_empty():
		return Vector4.ZERO
	var release: float = hits.back() + (0.60 if clip == Clip.COMBO else 1.0)
	var guard := smoothstep(0.30, 0.38, t) - smoothstep(release, release + 0.18, t)
	var pose := Vector4(guard, 0, 0, 0)
	for i in hits.size():
		var dt: float = t - hits[i]
		var heavy := clip == Clip.CROSS or i % 2 == 1
		var reach := smoothstep(-0.076, 0.0, dt)
		reach -= smoothstep(0.057 if heavy else 0.034, 0.21 if heavy else 0.20, dt)
		pose[2 if heavy else 1] += reach
		# Fabric trails the torso, then settles past its resting point.
		var flick := smoothstep(-0.025, 0.085, dt) - smoothstep(0.085, 0.26, dt)
		var settle := smoothstep(0.17, 0.30, dt) - smoothstep(0.30, 0.55, dt)
		pose.w += (flick - settle * 0.35) * (1.0 if heavy else 0.55)
	return pose


static func torso(clip: int, t: float, shots: Array = HITS[Clip.SMG], holster := HOLSTER) -> Vector2:
	# Lead with the body, then let the hand return a little before the waist.
	var weight := Vector2.ZERO
	if clip == Clip.SMG:
		var brace := smoothstep(DRAW - 0.09, AIM, t) - smoothstep(holster, holster + 0.43, t)
		var shock := gun_shock(t, shots)
		return Vector2(0, 0.28 * brace - 0.14 * shock.x - 0.16 * shock.y)
	if clip in [Clip.HURT, Clip.AOE]:
		return weight
	var hits: Array = HITS[clip]
	for i in hits.size():
		var dt: float = t - hits[i]
		var heavy := clip == Clip.CROSS or i % 2 == 1
		var coil := smoothstep(-0.13, -0.09, dt) - smoothstep(-0.09, -0.045, dt)
		var turn := smoothstep(-0.104, -0.009, dt) - smoothstep(0.058, 0.22, dt)
		weight[1 if heavy else 0] += turn - 0.14 * coil
	return weight
