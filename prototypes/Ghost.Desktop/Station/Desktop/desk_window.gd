extends PanelContainer

const S = preload("res://Station/Desktop/style.gd")
signal minimized
signal closed
signal fullscreen
var restore := Rect2()
var expanded := false
var moving := false
var anchor_offset := Vector2.ZERO
var title_bar: HBoxContainer
var title_label: Label
var mark: TextureRect
var content: Control
var stack: VBoxContainer
## Smallest size a window can be resized to.
var minimum := Vector2(360,220)
const GRIP = 6
var resizing := Vector2i.ZERO
var grab_rect := Rect2()
var grab_point := Vector2.ZERO

func configure(title: String, body: Control, initial: Rect2, key := "", glyph := "") -> void:
	name = key if not key.is_empty() else title
	clip_contents = true
	# The frame keeps a few pixels around the content: that border is where the window is resized.
	var frame := S.box(S.DARK if title == "Terminal" else S.PANEL, S.EDGE, GRIP, 7)
	frame.shadow_color = Color("#00000080")
	frame.shadow_size = 14
	frame.shadow_offset = Vector2(0,6)
	add_theme_stylebox_override("panel", frame)
	stack = S.column(0)
	add_child(stack)
	var strip := S.surface(0, Color("#192137"), Color.TRANSPARENT)
	stack.add_child(strip)
	title_bar = S.row(3)
	strip.add_child(title_bar)
	title_bar.mouse_filter = MOUSE_FILTER_STOP
	title_bar.mouse_default_cursor_shape = CURSOR_MOVE
	title_bar.gui_input.connect(_drag_title)
	mark = TextureRect.new()
	mark.texture = S.icon(glyph if not glyph.is_empty() else "mail" if title == "Messagerie" else title, 18)
	mark.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	mark.mouse_filter = MOUSE_FILTER_IGNORE
	title_bar.add_child(S.text(" ",9))
	title_bar.add_child(mark)
	title_label = S.text(" "+title,15)
	title_bar.add_child(title_label)
	title_bar.add_child(S.spacer())
	for spec in [["min","Réduire",minimized.emit],["max","Agrandir ou restaurer",toggle_maximize],["full","Plein écran (F11)",fullscreen.emit],["close","Fermer",closed.emit]]:
		var b := S.button("",spec[2],spec[0])
		b.name = "Window"+spec[0].capitalize()
		b.tooltip_text = spec[1]
		b.custom_minimum_size = Vector2(36,34)
		title_bar.add_child(b)
	set_content(body, title)
	position = initial.position
	size = initial.size
	mouse_filter = MOUSE_FILTER_STOP
	gui_input.connect(_edge_input)

## Swaps what the window shows (an application navigating to another screen) and its title.
func set_content(body: Control, title: String) -> void:
	if is_instance_valid(content) and content != body:
		stack.remove_child(content)
		content.queue_free()
	content = body
	content.size_flags_vertical = SIZE_EXPAND_FILL
	content.size_flags_horizontal = SIZE_EXPAND_FILL
	if content.get_parent() != stack: stack.add_child(content)
	if title_label: title_label.text = " "+title

func _edge(point: Vector2) -> Vector2i:
	if expanded: return Vector2i.ZERO
	var x := -1 if point.x <= GRIP else 1 if point.x >= size.x - GRIP else 0
	var y := -1 if point.y <= GRIP else 1 if point.y >= size.y - GRIP else 0
	return Vector2i(x,y)

func _cursor(edge: Vector2i) -> CursorShape:
	if edge == Vector2i.ZERO: return CURSOR_ARROW
	if edge.x == 0: return CURSOR_VSIZE
	if edge.y == 0: return CURSOR_HSIZE
	return CURSOR_FDIAGSIZE if edge.x == edge.y else CURSOR_BDIAGSIZE

## Drag any edge or corner to resize, like on a desktop computer.
func _edge_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT:
		resizing = _edge(event.position) if event.pressed else Vector2i.ZERO
		grab_rect = get_rect()
		grab_point = event.global_position
		if resizing != Vector2i.ZERO:
			set_meta("moved",true)
			accept_event()
	elif event is InputEventMouseMotion:
		if resizing == Vector2i.ZERO or not (event.button_mask & MOUSE_BUTTON_MASK_LEFT):
			resizing = Vector2i.ZERO
			mouse_default_cursor_shape = _cursor(_edge(event.position))
			return
		resize_by(event.global_position - grab_point)
		accept_event()

## Applies a resize drag of delta from the grabbed edge, keeping the window inside the desk and above its minimum.
func resize_by(delta: Vector2) -> void:
	var bounds: Vector2 = get_parent_control().size
	var rect := grab_rect
	if resizing.x > 0: rect.size.x = clampf(grab_rect.size.x + delta.x, minimum.x, bounds.x - grab_rect.position.x)
	if resizing.y > 0: rect.size.y = clampf(grab_rect.size.y + delta.y, minimum.y, bounds.y - grab_rect.position.y)
	if resizing.x < 0:
		var left := clampf(grab_rect.position.x + delta.x, 0, grab_rect.end.x - minimum.x)
		rect.size.x = grab_rect.end.x - left
		rect.position.x = left
	if resizing.y < 0:
		var top := clampf(grab_rect.position.y + delta.y, 0, grab_rect.end.y - minimum.y)
		rect.size.y = grab_rect.end.y - top
		rect.position.y = top
	position = rect.position
	size = rect.size

## Half-screen or full-screen placement, like Windows Snap: "left", "right", "max", "restore".
var snapped := ""
func snap(side: String) -> void:
	var bounds: Vector2 = get_parent_control().size
	if side == "max":
		if not expanded: toggle_maximize()
		return
	if side == "restore":
		if expanded: toggle_maximize()
		elif not snapped.is_empty():
			position = restore.position
			size = restore.size
			snapped = ""
			fit()
		return
	if expanded: toggle_maximize()
	if snapped.is_empty(): restore = get_rect()
	snapped = side
	set_meta("moved",true)
	size = Vector2(floorf(bounds.x/2),bounds.y)
	position = Vector2(0 if side == "left" else bounds.x-size.x,0)
	fit()

func _drag_title(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT:
		if event.double_click:
			toggle_maximize()
			return
		# Dropping a window against the left, right or top edge snaps it there.
		if moving and not event.pressed:
			var parent := get_parent_control()
			var local: Vector2 = event.global_position - parent.global_position
			if local.x <= 6: snap("left")
			elif local.x >= parent.size.x-6: snap("right")
			elif local.y <= 2: snap("max")
		elif event.pressed and not snapped.is_empty() and not expanded:
			# Dragging a snapped window gives it back its previous size, under the pointer.
			size = restore.size
			snapped = ""
		moving = event.pressed and not expanded
		if moving: set_meta("moved",true)
		anchor_offset = event.global_position - global_position
	if moving and event is InputEventMouseMotion:
		if not (event.button_mask & MOUSE_BUTTON_MASK_LEFT):
			moving = false
			return
		global_position = event.global_position - anchor_offset
		fit()

func toggle_maximize() -> void:
	moving = false
	if expanded:
		position = restore.position
		size = restore.size
	else:
		restore = get_rect()
	expanded = not expanded
	fit()

func fit() -> void:
	var bounds: Vector2 = get_parent_control().size
	if bounds.x < 1 or bounds.y < 1: return
	size = bounds if expanded else size.min(bounds).max(minimum.min(bounds))
	position = Vector2.ZERO if expanded else position.clamp(Vector2.ZERO,(bounds-size).max(Vector2.ZERO))
