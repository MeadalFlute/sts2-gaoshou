extends Sprite2D
## Atlas indices correspond to the distinct drawings in tools/clips.py.

const M := preload("motion.gd")
const SWEEP := preload("parts/sweep.png")
const FALL := preload("parts/fall.png")
const LEFT := [13, 14, 15, 16, 17, 18, 19, 40, 20, 41, 21]
const LAST_LEFT := [13, 14, 15, 16, 17, 18, 19, 42, 43]
const FALL_TIMES := [
	0.00, 0.07, 0.13, 0.18, 0.23, 0.28, 0.33, 0.39, 0.45, 0.52,
	0.61, 0.68, 0.74, 0.79, 0.84, 0.89, 0.94, 1.00, 1.12, 1.19,
	1.25, 1.30, 1.35, 1.39, 1.43, 1.48, 1.54, 1.61, 1.70,
]


static func sweep_frame(t: float, cuts := 2, hold := M.SWEEP_HOLD) -> int:
	if t < M.REACH or t >= M.put_away(cuts, hold):
		return -1
	if t < M.DRAW:
		return floori(lerpf(0, 3, inverse_lerp(M.REACH, M.DRAW, t)))
	if t < M.CUT_R:
		return floori(lerpf(3, 13, inverse_lerp(M.DRAW, M.CUT_R, t)))
	var end := M.landing(cuts)
	if t < end:
		var pair := floori((t - M.CUT_R) / (2 * M.CUT + M.RAISE))
		var u := (t - M.cut_start(pair * 2)) / M.CUT
		if u < 1.0 and t < M.cut_start(pair * 2 + 1):
			var path := LAST_LEFT if 2 * pair + 1 == cuts else LEFT
			return path[clampi(floori(u * path.size()), 0, path.size() - 1)]
		if u < 2:
			return 22 + clampi(floori((u - 1) * 6), 0, 5)
		return 32 + mini(2, floori((u - 2) * M.CUT / 0.04))
	var dt := t - end
	if dt < hold:
		return (44 + floori(2 * dt / hold)) if cuts % 2 else (28 + floori(4 * dt / hold))
	dt -= hold
	if cuts % 2:
		# The take ends on the left too. Drop the blade straight to the belt.
		if dt < 0.10:
			return 46 + floori(dt / 0.05)
		dt -= 0.10
	else:
		if dt < M.RAISE:
			return 32 + floori(dt / 0.04)
		if dt < 0.32:
			return 12 - floori((dt - M.RAISE) / 0.02)
		dt -= 0.32
	return 35 + mini(4, floori(dt / 0.044))


func sample(clip: int, t: float, cuts := 2, hold := M.SWEEP_HOLD) -> void:
	var death := clip == M.Clip.DEATH
	var index := -1
	if death:
		index = FALL_TIMES.bsearch(t, false) - 1
	elif clip == M.Clip.AOE:
		index = sweep_frame(t, cuts, hold)
	visible = index >= 0
	if not visible:
		return
	var sheet := FALL if death else SWEEP
	if sheet != texture:
		centered = false
		texture = sheet
		hframes = 6
		vframes = 5 if death else 8
		offset = Vector2(-224, -315) if death else Vector2(-352, -429)
	frame = index
