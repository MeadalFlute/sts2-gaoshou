extends Polygon2D
## One UV grid per painting. All masks are in the original artwork coordinates.

const M := preload("motion.gd")
const COLS := 24
const ROWS := 32
const FRAME_TIME := 1.0 / 24.0
var base := PackedVector2Array()
var anchor: Vector2
var seated := false
var guides: Node2D
var _source_path := ""
var _sprite: Sprite2D
var _clock := 0.0
var _pending := 0.0


func bind_pose(path: String, sitting: bool) -> void:
	_source_path = path
	seated = sitting
	if is_node_ready():
		_attach()


func _ready() -> void:
	set_process(false)
	var faces := []
	for row in ROWS:
		for col in COLS:
			var k := row * (COLS + 1) + col
			faces.append(PackedInt32Array([k, k + 1, k + COLS + 2, k + COLS + 1]))
	polygons = faces
	if _source_path.is_empty():
		guides = Node2D.new()
		add_child(guides)
		guides.draw.connect(_draw_grid)
	else:
		_attach()


func _attach() -> void:
	hide()
	_sprite = get_parent() as Sprite2D
	if not _sprite:
		return
	if not _sprite.texture_changed.is_connected(_sync_texture):
		_sprite.texture_changed.connect(_sync_texture)
	_sync_texture()


func _exit_tree() -> void:
	if _sprite:
		_sprite.texture_changed.disconnect(_sync_texture)
		_release_sprite()
		_sprite = null
		request_ready()


func _release_sprite() -> void:
	if texture:
		_sprite.self_modulate = self_modulate
		texture = null
		hide()
		set_process(false)


func _sync_texture() -> void:
	# RitsuLib owns the sprite. Let death cues and unrelated artwork draw normally.
	_release_sprite()
	var art := _sprite.texture
	if not art or art.resource_path != _source_path:
		return
	_set_art(seated, art)
	position = _sprite.get_rect().position + anchor
	_clock = 0.0
	_pending = 0.0
	_pose(0.0, false)
	self_modulate = _sprite.self_modulate
	_sprite.self_modulate.a = 0.0
	show()
	set_process(true)


func _process(delta: float) -> void:
	if not is_visible_in_tree():
		return
	_clock += delta
	_pending += delta
	if _pending >= FRAME_TIME:
		_pending = fmod(_pending, FRAME_TIME)
		_pose(_clock, false)


func _set_art(sitting: bool, art: Texture2D) -> void:
	seated = sitting
	texture = art
	anchor = Vector2(594, 1185) if seated else Vector2(483, 755)
	var area := Rect2(195, 82, 798, 1124) if seated else Rect2(262, 4, 445, 762)
	base.clear()
	for row in ROWS + 1:
		for col in COLS + 1:
			base.append(area.position + area.size * Vector2(float(col) / COLS, float(row) / ROWS))
	uv = base


func sample(clip: int, t: float, debug: bool) -> void:
	visible = clip in [M.Clip.SHOP, M.Clip.REST]
	if not visible:
		return
	if not texture or seated != (clip == M.Clip.REST):
		var sitting := clip == M.Clip.REST
		_set_art(sitting, load("res://parts/rest.png" if sitting else "res://parts/shop.png"))
	_pose(t, debug)


func _pose(t: float, debug: bool) -> void:
	var clip := M.Clip.REST if seated else M.Clip.SHOP
	var phase := TAU * t / M.duration(clip)
	var breath := sin(phase - 0.25)
	var thought := (0.5 - 0.5 * cos(phase)) ** 2
	var flicker := 0.5 + 0.22 * sin(phase * 5) + 0.16 * sin(phase * 9 + 0.4) + 0.12 * sin(phase * 14)
	var vertices := PackedVector2Array()
	var colors := PackedColorArray()
	for p in base:
		var d := Vector2.ZERO
		var warmth := 0.0
		if seated:
			var chest := 1.0 - smoothstep(310, 560, p.y)
			var hood := (1.0 - smoothstep(250, 395, p.y)) * smoothstep(350, 520, p.x)
			var hand := smoothstep(690, 770, p.x) * (1.0 - smoothstep(390, 540, p.y))
			hand *= smoothstep(260, 337, p.y)
			var hem := (1.0 - smoothstep(300, 470, p.x)) * smoothstep(490, 930, p.y)
			hem *= 1.0 - smoothstep(935, 1000, p.y)
			d += Vector2(-4, -6) * breath * chest
			d += (p - Vector2(620, 330)).orthogonal() * (-0.065 * thought * hood)
			d += Vector2(7, -11) * hand * sin(phase + 0.62)
			d += Vector2(8, -3) * hem * sin(phase - 1.3 - p.y * 0.003)
			warmth = smoothstep(620, 875, p.x) * (0.18 + 0.82 * flicker)
		else:
			var chest := 1.0 - smoothstep(155, 316, p.y)
			var chin := 1.0 - smoothstep(150, 273, p.y)
			var hem := (1.0 - smoothstep(335, 412, p.x)) * smoothstep(185, 570, p.y)
			hem *= 1.0 - smoothstep(620, 664, p.y)
			d += Vector2(-2, -3.5) * breath * chest
			# The glove touching the chin follows the same arc as the hood.
			d += (p - Vector2(530, 192)).orthogonal() * (-0.083 * thought * chin)
			d += Vector2(12, -4) * hem * sin(phase * 2 - p.y * 0.004)
		vertices.append(p - anchor + d)
		colors.append(Color(1 + 0.14 * warmth, 1 - 0.04 * warmth, 1 - 0.17 * warmth))
	polygon = vertices
	vertex_colors = colors
	if guides:
		guides.visible = debug
		if debug:
			guides.queue_redraw()


func _draw_grid() -> void:
	var points := polygon
	var ink := Color("7deac6", 0.55)
	for row in range(0, ROWS + 1, 2):
		var start := row * (COLS + 1)
		guides.draw_polyline(points.slice(start, start + COLS + 1), ink, 1.6, true)
	for col in range(0, COLS + 1, 2):
		var line := PackedVector2Array()
		for row in ROWS + 1:
			line.append(points[row * (COLS + 1) + col])
		guides.draw_polyline(line, ink, 1.6, true)
