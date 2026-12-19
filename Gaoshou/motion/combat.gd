extends Node2D
## The game supplies contacts, not a video length. Only this clock advances poses.

signal finished

const M := preload("motion.gd")
const Puppet := preload("puppet.gd")
const Frames := preload("frames.gd")
const C := M.Clip
const PUNCH_PEAK := 0.43
const PUNCH_GAP := 0.26
const FLOOR := Vector2(0, 200)
var puppet := Puppet.new()
var frames := Frames.new()
var clip := C.IDLE
var time := 0.0
var wind := 0.0
var speed := 1.0
var hold := 0.0
var cuts := 0
var pending := 0
var next_heavy := false
var ready_to_draw := false
var _ink := Color.WHITE


func _enter_tree() -> void:
	if ready_to_draw and get_parent() is Sprite2D:
		get_parent().self_modulate.a = 0.0


func _ready() -> void:
	# Child of the original 512px sprite: inherit its scale, opacity and facing.
	position = FLOOR
	puppet.scale = Vector2.ONE * (330.0 / 1010.0)
	puppet.position = -Puppet.SOLE * puppet.scale
	frames.scale = Vector2.ONE * (330.0 / 311.0)
	add_child(puppet)
	add_child(frames)
	if puppet.skeleton.get_bone_count() != 12 or puppet.arm_art.size() != 2:
		hide()
		set_process(false)
		return
	ready_to_draw = true
	_draw_pose()
	var sprite := get_parent() as Sprite2D
	if sprite:
		_ink = sprite.self_modulate
		sprite.self_modulate.a = 0


func _exit_tree() -> void:
	if ready_to_draw and get_parent() is Sprite2D:
		get_parent().self_modulate = _ink


func cue(id: String, wait: float, scale_factor: float, upper := true) -> void:
	if clip == C.DEATH and id != "revive":
		return
	set_process(true)
	speed = 1.0 / maxf(0.08, scale_factor)
	hold = wait
	match id:
		"sweep":
			if clip != C.AOE or time >= M.landing(cuts) + hold:
				time = 0.025
				cuts = 0
			elif time >= M.landing(cuts):
				time = M.landing(cuts)
			cuts += 1
			clip = C.AOE
			puppet.sweep_return = M.put_away(cuts, hold)
		"gun":
			var guns := puppet.weapons
			if clip != C.SMG or time >= guns.holster:
				clip = C.SMG
				time = M.DRAW - 0.11
				guns.hits = []
			# Preserve simultaneous shots and the upper/lower phase across enemies.
			while guns.hits.size() >= 2 and guns.hits[1] < time - 0.30:
				guns.hits = guns.hits.slice(2)
			var fire := maxf(time, M.AIM)
			if not guns.hits.is_empty():
				fire = maxf(fire, guns.hits.back() + M.SHOT)
			if upper != (guns.hits.size() % 2 == 0):
				guns.hits.append(-10.0)
			guns.hits.append(fire)
			guns.holster = fire + M.SHOT + hold * speed
		"punch":
			var guarding := clip in [C.JAB, C.CROSS]
			if guarding and time < 0.30 + PUNCH_GAP:
				pending += 1
			else:
				_punch(0.30, guarding)
		"hit":
			time = M.HURT_CONTACT if clip == C.HURT else 0.0
			clip = C.HURT
		"dead":
			clip = C.DEATH
			time = 0.0
		"idle", "revive":
			_idle()
	if clip not in [C.JAB, C.CROSS]:
		pending = 0
	if ready_to_draw:
		_draw_pose()


func _punch(start: float, guarding: bool) -> void:
	clip = C.CROSS if next_heavy else C.JAB
	next_heavy = not next_heavy
	puppet.from_guard = guarding
	time = start


func _idle() -> void:
	clip = C.IDLE
	speed = 1.0
	time = 0.0
	pending = 0


func _process(delta: float) -> void:
	wind = fposmod(wind + delta, M.PERIOD)
	var advance := delta * speed
	# Skip the lab lead-in; the first flash belongs near the game's 130ms hit.
	if clip == C.AOE and time < M.CUT_R:
		advance = _accelerate(advance, 0.025, M.CUT_R, 0.09)
	elif clip == C.SMG and time < M.AIM:
		advance = _accelerate(advance, M.DRAW - 0.11, M.AIM, M.SHOT)
	time += advance
	var end := INF
	match clip:
		C.IDLE:
			time = wind
		C.JAB, C.CROSS:
			while pending > 0 and time >= 0.30 + PUNCH_GAP:
				pending -= 1
				_punch(time - PUNCH_GAP, true)
			end = PUNCH_PEAK + 0.21 + hold * speed + 0.18
		C.HURT:
			end = M.RECOVERED + hold + 0.70
		C.AOE:
			end = puppet.sweep_return + 0.326
		C.SMG:
			end = puppet.weapons.holster + 0.64
		C.DEATH:
			if time >= Frames.FALL_TIMES.back():
				_draw_pose()
				set_process(false)
				finished.emit()
				return
	if time >= end:
		_idle()
		finished.emit()
	_draw_pose()


func _accelerate(dt: float, start: float, target: float, budget: float) -> float:
	var rate := (target - start) / budget
	return dt + minf(dt, (target - time) / rate) * (rate - 1)


func _draw_pose() -> void:
	frames.sample(clip, time, cuts, hold)
	puppet.visible = not frames.visible
	if not puppet.visible:
		return
	# Stretch only the static part of a hold. The cape keeps its own phase.
	var t := time
	if clip == C.HURT and t > M.RECOVERED:
		t = M.LOWER + maxf(0, t - M.RECOVERED - hold)
	elif clip in [C.JAB, C.CROSS] and t >= PUNCH_PEAK + 0.21:
		var release := PUNCH_PEAK + 0.21 + hold * speed
		t = minf(t, PUNCH_PEAK + 1.0) if t < release else PUNCH_PEAK + 1.0 + t - release
	puppet.pose(clip, t, wind)
