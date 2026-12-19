extends Node2D
## One continuous pose, sampled in artwork pixels. No timers, queued attacks
## or combat hooks. The preview and combat share the same sampler.

const Motion := preload("motion.gd")
const BREATH := Motion.PERIOD
const HIP := Vector2(730, 462)
const NECK := Vector2(749, 213)
const SOLE := Vector2(737, 1056)
# Shoulder, elbow, sleeve opening. Far is the fighter's left (screen right).
const ARM_REST := [
	[Vector2(813, 317), Vector2(951, 349), Vector2(1028, 322)],
	[Vector2(648, 330), Vector2(613, 419), Vector2(694, 391)]
]
const GUARD := [
	[Vector2(818, 310), Vector2(884, 446), Vector2(926, 371)],
	[Vector2(654, 329), Vector2(680, 447), Vector2(748, 373)]
]
const BLOCK := [
	[Vector2(814, 310), Vector2(887, 396), Vector2(901, 306)],
	[Vector2(655, 325), Vector2(700, 400), Vector2(769, 301)]
]
const REACH := [
	[Vector2(844, 299), Vector2(1005, 281), Vector2(1121, 275)],
	[Vector2(729, 319), Vector2(919, 293), Vector2(1060, 271)]
]
const COVER := [
	[Vector2(768, 327), Vector2(791, 462), Vector2(848, 407)],
	[Vector2(640, 322), Vector2(653, 431), Vector2(719, 345)]
]

var skeleton := Skeleton2D.new()
var bones := {}
var sockets: Dictionary[Node2D, Bone2D] = {}
var collar: Polygon2D
var sleeve_order: int
var arm_art := []
var front_sleeve: Sprite2D
var chest_hand: Sprite2D
var weapons := preload("weapons.gd").new()
var sweep_return := Motion.put_away(2)
var from_guard := false
var show_bones := false
var debug_lines := Node2D.new()

const SLEEVE_LENGTH := 104.0
const CUFF_OVERLAP := 18.0


func _ready() -> void:
	texture_filter = CanvasItem.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	skeleton.name = "Skeleton2D"
	add_child(skeleton)
	_joint("Ground", "", SOLE)
	_joint("Hip", "Ground", HIP)
	_joint("Chest", "Hip", HIP)
	_joint("Hood", "Chest", NECK)
	_joint("Cape", "Chest", Vector2(694, 277))
	_joint("Hem", "Cape", Vector2(596, 552))
	var legs := _mesh("legs", Vector2(360, 440), ["Hip", "Ground"], 530, 966)
	var cape := _mesh("cape", Vector2(270, 144), ["Chest", "Cape", "Hem"], 294, 834)
	# Same UVs, weights and rest shape: only the collar is in front of the shirt.
	collar = cape.duplicate()
	collar.name = "collar"
	collar.texture = preload("parts/scarf.png")
	add_child(collar)
	var shirt := _socket("Chest")
	var hood := _socket("Hood")
	_sprite("chest", shirt, Vector2(610, 240) - HIP)
	_sprite("hood", hood, Vector2(600, 0) - NECK)
	for i in 2:
		var side := "near" if i else "far"
		_joint(side, "Chest", ARM_REST[i][0])
		_joint(side + "Elbow", side, ARM_REST[i][1])
		_joint(side + "Hand", side + "Elbow", ARM_REST[i][2])
		var upper := _sprite("upper", _socket(side), Vector2(-48,-56))
		if i:
			front_sleeve = _sprite("upper_front", _socket(side), upper.offset)
		var lower := _sprite("lower", _socket(side + "Elbow"), Vector2(-52,-58))
		var outlines := []
		for fabric in [upper, lower]:
			var ink: Sprite2D = fabric.duplicate()
			_socket(side if fabric == upper else side + "Elbow").add_child(ink)
			ink.self_modulate = Color("725665")
			outlines.append(ink)
		var hand := _socket(side + "Hand")
		# Each wrap starts inside the black sleeve. Orient each drawing's
		# cuff axis along +X once, then rotate only with the forearm.
		var palm := _sprite("palm_" + side, hand, Vector2(-35,-107) if i else Vector2(-30,-121))
		if not i:
			chest_hand = _sprite("palm_near", hand, Vector2(-35, -107))
			chest_hand.rotation = -0.43
			chest_hand.scale = Vector2(0.92, -0.92)
		var ready := _sprite("guard_" + side, hand, Vector2(-35,-112) if i else Vector2(-67,-124))
		var fist := _sprite("fist_" + side, hand, Vector2(-36,-64) if i else Vector2(-32,-50))
		palm.rotation = 0.34
		ready.rotation = 0.57 if i else PI / 2.0
		ready.scale = Vector2.ONE * 1.06
		fist.scale = Vector2.ONE * (0.92 if i else 1.03)
		arm_art.append({ "upper": upper, "lower": lower, "outlines": outlines,
			"palm": palm, "guard": ready, "fist": fist })
	weapons.setup(self)
	# Z is shared with the whole combat canvas. Keep all art at the host's
	# Z and use sibling order for occlusion, independent of the bone hierarchy.
	var far: Dictionary = arm_art[0]
	var near: Dictionary = arm_art[1]
	var order := [
		cape, far.outlines[0].get_parent(), far.outlines[1].get_parent(),
		far.upper.get_parent(), shirt, legs, far.lower.get_parent(),
		near.outlines[0].get_parent(), near.outlines[1].get_parent(),
		near.upper.get_parent(), collar, hood, far.palm.get_parent(),
		front_sleeve.get_parent(), weapons.guns[0], near.lower.get_parent(),
		near.palm.get_parent(), weapons.guns[1],
	]
	for item in order:
		move_child(item, -1)
	sleeve_order = near.lower.get_parent().get_index()
	add_child(debug_lines)
	debug_lines.draw.connect(_draw_rig)
	pose(Motion.Clip.IDLE, 0)


func _joint(id: String, parent: String, point: Vector2) -> void:
	var bone := Bone2D.new()
	bone.name = id
	bone.set_autocalculate_length_and_angle(false)
	bone.length = 100
	(skeleton if parent.is_empty() else bones[parent]).add_child(bone)
	bone.global_position = to_global(point)
	bone.rest = bone.transform
	bones[id] = bone


func _socket(joint: String) -> Node2D:
	var pivot := Node2D.new()
	add_child(pivot)
	sockets[pivot] = bones[joint]
	return pivot


func _sprite(part: String, parent: Node2D, offset: Vector2) -> Sprite2D:
	var art := Sprite2D.new()
	art.texture = load(get_script().resource_path.get_base_dir().path_join("parts/" + part + ".png"))
	art.centered = false
	art.offset = offset
	parent.add_child(art)
	return art


func _mesh(part: String, origin: Vector2, chain: Array, start: float, end: float) -> Polygon2D:
	# Vertical weight ramps keep the feet pinned and avoid a hinge in the fabric.
	var skin := Polygon2D.new()
	skin.name = part
	skin.texture = load(get_script().resource_path.get_base_dir().path_join("parts/" + part + ".png"))
	add_child(skin)
	skin.skeleton = skin.get_path_to(skeleton)
	var vertices := PackedVector2Array()
	var uv := PackedVector2Array()
	var faces := []
	var weights := []
	for id in chain:
		weights.append([])
	const COLS := 10
	const ROWS := 18
	for row in ROWS + 1:
		for col in COLS + 1:
			var p := skin.texture.get_size() * Vector2(col / float(COLS), row / float(ROWS))
			vertices.append(p + origin)
			uv.append(p)
			var f := clampf((p.y + origin.y - start) / (end - start), 0.0, 1.0) * (chain.size() - 1)
			for j in chain.size():
				weights[j].append(smoothstep(0.0, 1.0, 1.0 - absf(f - j)))
			if col > 0 and row > 0:
				var k := vertices.size() - 1
				faces.append(PackedInt32Array([k-COLS-2, k-COLS-1, k, k-1]))
	skin.polygon = vertices
	skin.uv = uv
	skin.polygons = faces
	for j in chain.size():
		skin.add_bone(skeleton.get_path_to(bones[chain[j]]), PackedFloat32Array(weights[j]))
	return skin


func pose(clip: int, time: float, phase := -1.0) -> Vector4:
	var action := Motion.sample(clip, time, weapons.hits, weapons.holster)
	if from_guard and time < 0.38 and clip in [Motion.Clip.JAB, Motion.Clip.CROSS]:
		action.x = 1.0
	var guard := action.x
	var jab := action.y
	var cross := action.z
	var reach := 0.0
	if clip == Motion.Clip.AOE:
		reach = smoothstep(0.025, Motion.REACH, time) - smoothstep(sweep_return, sweep_return + 0.326, time)
	chest_hand.visible = reach > 0.57
	var torso := Motion.torso(clip, time, weapons.hits, weapons.holster)
	var blocking := clip == Motion.Clip.HURT
	var recoil := Motion.recoil(time) if blocking else 0.0
	# Fade breathing out on entering a hold. Keep the existing punch accents.
	var motion := 1.0 - guard
	if clip in [Motion.Clip.JAB, Motion.Clip.CROSS, Motion.Clip.COMBO]:
		var last: float = Motion.HITS[clip].back()
		motion = maxf(motion, 1.0 - smoothstep(last + 0.21, last + 0.55, time))
	var cycle := TAU * (time if phase < 0 else phase) / BREATH
	var breath := sin(cycle) * motion
	var lift := lerpf(0.5, 1.0, guard) * motion
	var rise := sin(cycle) * lift
	var drive := 0.58 * torso.x + torso.y
	var shift := Vector2(79 * drive - 10 * guard, 4 * rise + 22 * guard - 9 * drive)
	shift += Vector2(-58, 7) * recoil
	if clip == Motion.Clip.SMG:
		shift.y += 17 * Motion.aim(time, weapons.holster)
	bones.Hip.position = HIP - SOLE + shift
	bones.Hip.rotation = 0.085 * torso.y
	bones.Chest.rotation = 0.016 * breath - 0.055 * guard + 0.27 * drive - 0.18 * recoil
	bones.Chest.scale = Vector2(1.0 - 0.09 * torso.y, 1.0 - 0.023 * rise)
	bones.Hood.rotation = -0.70 * bones.Chest.rotation + 0.025 * sin(cycle - 0.7) * motion + 0.10 * guard - 0.11 * recoil
	bones.Hood.position = NECK - HIP + Vector2(4 * breath, 5 * rise + 4 * guard - 9 * cross)
	# A held block arrests the fighter, not the wind. Keep idle phase on release.
	var wind := 1.0 if blocking else motion
	bones.Cape.rotation = 0.042 * sin(cycle - 0.65) * wind + 0.02 * drive + 0.17 * action.w + 0.10 * recoil
	bones.Hem.rotation = 0.08 * sin(cycle - 1.5) * wind + 0.34 * action.w + 0.13 * recoil
	var chest: Transform2D = global_transform.affine_inverse() * bones.Chest.global_transform
	var shoulders := [chest * (ARM_REST[0][0] - HIP), chest * (ARM_REST[1][0] - HIP)]
	weapons.sample(clip, time, shoulders)
	for i in 2:
		var side := "near" if i else "far"
		var hit := cross if i else jab
		var retract := jab if i else cross
		var sway := cycle + (0.45 if i else -0.40) * guard * (1.0 - hit)
		var pts := []
		for j in 3:
			var ready: Vector2 = BLOCK[i][j] if blocking else GUARD[i][j]
			var p: Vector2 = ARM_REST[i][j].lerp(ready, guard).lerp(REACH[i][j], hit)
			p = p.lerp(COVER[i][j], retract)
			p += Vector2((3 + 3 * j) * motion * sin(sway - j * 0.35), (6 + 2 * j) * lift * sin(sway - j * 0.22))
			if j == 1:
				p += Vector2(6, 25) * sin(PI * hit)
			p = HIP + (p - HIP).rotated(-0.18 * recoil) + shift + Vector2(42 * drive, 0)
			pts.append(p)
		if reach > 0:
			# Only the empty-handed reach is rigged. Match the cloak-side
			# grip in the drawings, turning the forearms without shrinking them.
			var forearm: Vector2 = pts[2] - pts[1]
			pts[1] = pts[1].lerp(Vector2(583, 355) if i else Vector2(946, 395), reach)
			pts[1].y += (0 if i else 64) * sin(reach * PI)
			pts[2] = pts[1] + forearm.slerp(Vector2(4, 64) if i else Vector2(-67, -27), reach)
		elif weapons.blend > 0.0:
			var goal: Array = weapons.arms[i]
			for j in 3:
				pts[j] = pts[j].lerp(goal[j], weapons.blend)
		var a: Vector2 = pts[1] - pts[0]
		var b: Vector2 = pts[2] - pts[1]
		_place(side, pts[0], a.angle())
		_place(side + "Elbow", pts[1], b.angle())
		bones[side + "Hand"].transform = Transform2D(0.0, Vector2(b.length(), 0))
		var pieces: Dictionary = arm_art[i]
		pieces.upper.scale = Vector2(a.length() / 118.0, 1.08 + 0.10 * hit)
		if i:
			var sleeve: Node2D = pieces.lower.get_parent()
			var behind := sleeve.get_index() < collar.get_index()
			if behind != (reach > 0):
				move_child(sleeve, collar.get_index() if reach > 0 else sleeve_order)
			front_sleeve.scale = pieces.upper.scale
			front_sleeve.self_modulate.a = smoothstep(0.0, 0.3, hit)
		pieces.lower.scale = Vector2((b.length() + CUFF_OVERLAP) / SLEEVE_LENGTH, 1.06)
		# Both ink silhouettes sit below both fabric fills. Only the outer
		# contour remains visible where the two sections meet at the elbow.
		pieces.outlines[0].scale = pieces.upper.scale + Vector2(0.043, 0.066)
		pieces.outlines[1].scale = pieces.lower.scale + Vector2(0.043, 0.066)
		var empty := not weapons.guns[i].visible
		pieces.fist.visible = hit > 0.52
		var closed := i == 1 and reach > 0.73
		pieces.palm.visible = empty and maxf(guard, weapons.blend) < 0.42 and not pieces.fist.visible and not closed
		pieces.guard.visible = empty and not (pieces.palm.visible or pieces.fist.visible)
		if not i and chest_hand.visible:
			pieces.palm.visible = false
	var inverse := global_transform.affine_inverse()
	for pivot in sockets:
		pivot.transform = inverse * sockets[pivot].global_transform
	debug_lines.visible = show_bones
	if show_bones:
		debug_lines.queue_redraw()
	return action


func _place(id: String, point: Vector2, angle: float) -> void:
	bones[id].global_transform = global_transform * Transform2D(angle, point)


func _draw_rig() -> void:
	for bone in bones.values():
		var p := to_local(bone.global_position)
		if bone.get_parent() is Bone2D:
			var a := to_local(bone.get_parent().global_position)
			debug_lines.draw_line(a, p, Color("101f29"), 11, true)
			debug_lines.draw_line(a, p, Color("7deac6"), 5, true)
		debug_lines.draw_circle(p, 13, Color("172529"), true, -1, true)
		debug_lines.draw_circle(p, 8, Color("ffd58c"), true, -1, true)
