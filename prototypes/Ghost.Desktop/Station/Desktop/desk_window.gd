extends PanelContainer

const S = preload("res://Station/Desktop/style.gd")
signal minimized
signal closed
var restore := Rect2()
var expanded := false
var moving := false
var anchor_offset := Vector2.ZERO
var title_bar: HBoxContainer

func configure(title: String, content: Control, initial: Rect2) -> void:
	name = title
	var frame := S.box(S.DARK if title == "Terminal" else S.PANEL, S.EDGE, 1, 7)
	frame.shadow_color = Color("#00000080")
	frame.shadow_size = 14
	frame.shadow_offset = Vector2(0,6)
	add_theme_stylebox_override("panel", frame)
	var stack := S.column(0)
	add_child(stack)
	var strip := S.surface(0, Color("#192137"), Color.TRANSPARENT)
	stack.add_child(strip)
	title_bar = S.row(3)
	strip.add_child(title_bar)
	title_bar.mouse_filter = MOUSE_FILTER_STOP
	title_bar.mouse_default_cursor_shape = CURSOR_MOVE
	title_bar.gui_input.connect(_drag_title)
	var mark := TextureRect.new()
	mark.texture = S.icon("mail" if title == "Messagerie" else title, 18)
	mark.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	mark.mouse_filter = MOUSE_FILTER_IGNORE
	title_bar.add_child(S.text(" ",9))
	title_bar.add_child(mark)
	title_bar.add_child(S.text(" "+title,15))
	title_bar.add_child(S.spacer())
	for spec in [["min","Réduire",minimized.emit],["max","Agrandir ou restaurer",toggle_maximize],["close","Fermer",closed.emit]]:
		var b := S.button("",spec[2],spec[0])
		b.tooltip_text = spec[1]
		b.custom_minimum_size = Vector2(36,34)
		title_bar.add_child(b)
	content.size_flags_vertical = SIZE_EXPAND_FILL
	stack.add_child(content)
	position = initial.position
	size = initial.size

func _drag_title(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT:
		if event.double_click:
			toggle_maximize()
			return
		moving = event.pressed and not expanded
		if moving: set_meta("moved",true)
		anchor_offset = get_global_mouse_position() - global_position
	if moving and event is InputEventMouseMotion:
		if not (event.button_mask & MOUSE_BUTTON_MASK_LEFT):
			moving = false
			return
		global_position = get_global_mouse_position() - anchor_offset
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
	size = bounds if expanded else size.min(bounds)
	position = Vector2.ZERO if expanded else position.clamp(Vector2.ZERO,(bounds-size).max(Vector2.ZERO))
