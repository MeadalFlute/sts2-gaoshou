extends RefCounted
## Weapon poses in artwork coordinates, in the same space as the puppet.

const M := preload("motion.gd")
const AIMING := [
	[Vector2(945, 318), Vector2(1031, 289)],
	[Vector2(652, 436), Vector2(776, 409)]
]
const LOW := [
	[Vector2(884, 400), Vector2(911, 487)],
	[Vector2(568, 400), Vector2(583, 486)]
]

var arms := [[], []]
var blend := 0.0
var guns: Array[Sprite2D] = []
var flashes: Array[Sprite2D] = []
var hits: Array = M.HITS[M.Clip.SMG]
var holster := M.HOLSTER


func setup(puppet: Node2D) -> void:
	for i in 2:
		var gun := Sprite2D.new()
		puppet.add_child(gun)
		gun.centered = false
		gun.texture = preload("parts/smg_near.png") if i else preload("parts/smg_far.png")
		gun.offset = Vector2(-7, -40) if i else Vector2(-6, -43)
		gun.scale = Vector2.ONE * 3.05
		guns.append(gun)
		var flash := Sprite2D.new()
		gun.add_child(flash)
		flash.texture = preload("parts/flash.png")
		flash.centered = false
		flash.offset = Vector2(-2, -49)
		flash.position = Vector2(101, -21) if i else Vector2(78, -26)
		flashes.append(flash)


func sample(clip: int, t: float, shoulders: Array) -> void:
	blend = 0.0
	for i in 2:
		guns[i].visible = false
		flashes[i].visible = false
	if clip != M.Clip.SMG:
		return
	blend = smoothstep(M.DRAW - 0.11, M.DRAW, t) - smoothstep(holster + 0.34, holster + 0.64, t)
	if blend <= 0:
		return
	var raised := M.aim(t, holster)
	var shock := M.gun_shock(t, hits)
	for i in 2:
		var kick := 0.0
		var fire := 0.0
		for j in range(i, hits.size(), 2):
			var dt: float = t - hits[j]
			if dt >= 0 and dt < M.SHOT:
				kick = smoothstep(0, 0.031, dt) - smoothstep(0.031, M.SHOT, dt)
				fire = 1.0 - smoothstep(0.018, 0.074, dt)
		var shoulder: Vector2 = shoulders[i] + Vector2(-12, -8) * shock[i]
		var elbow: Vector2 = LOW[i][0].lerp(AIMING[i][0], raised)
		var wrist: Vector2 = LOW[i][1].lerp(AIMING[i][1], raised)
		elbow += Vector2(-18, -9) * kick + Vector2(-13, -5) * shock[i]
		wrist += Vector2(-31, -13) * kick
		arms[i] = [shoulder, elbow, wrist]
		guns[i].visible = blend >= 0.999
		guns[i].position = arms[i][2]
		guns[i].rotation = 1.42 * (1 - raised) - 0.115 * kick - (0.069 if i else 0.0)
		flashes[i].visible = fire > 0
		flashes[i].scale = Vector2(0.38 + 0.48 * fire, 0.25 + 0.40 * fire)
		flashes[i].modulate.a = fire
