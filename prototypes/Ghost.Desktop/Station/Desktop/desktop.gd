extends Control
## UI only. The station owns navigation, profile and the simulated mission.
signal requested(route: String)
const S = preload("res://Station/Desktop/style.gd")
const DeskWindow = preload("res://Station/Desktop/desk_window.gd")
const Monitor = preload("res://Station/Desktop/monitor.gd")
const BANNER = 54
const SHORTCUTS = ["Missions","Terminal","Fichiers","Messagerie","Alertes","Enquête","Cours"]
## System tools, in the Applications menu.
const TOOLS = ["SIEM","Réseau","Bloc-notes","Tâches","Intranet","Paramètres"]
## Last night: NULL targets the operator's own station; the alert and the banner lead to the Terminal.
var finale := false
## Builds the content of a tool window (key -> Control), provided by the station; null keeps the built-in one.
var factory: Callable
var session: Dictionary = {}
## No new mission waiting: every available operation is done.
var done := false
## OP-01 completed: the lab, the rules and the investigation board are open.
var unlocked := false
## The mission the desktop talks about (active, next, or last), written by the station.
var mission := {"code":"OP-01","title":"Night Shift","client":"Kivu Systems","site":"kivu-gw","severity":"critique","alert":"Échecs de connexion SSH répétés"}
var active := false
var muted := false
var level := "Recrue"
## Wallpaper tint of the chosen ambience, and the installed system version.
var tint := Color.WHITE
## Background image chosen in the settings.
var background := "res://Station/Desktop/lubumbashi.webp"
var version := "4.2"
## The window shown full screen (top bar and banner hidden), or "".
var full := ""
var full_was_expanded := false
var top: PanelContainer
var context: PopupMenu
## The operator's callsign, shown in the top bar.
var user := "Opérateur"
var px := 16
## Next step written by the station from the profile; empty falls back to a generic hint.
var objective := ""
## Reduced motion: indicators update slowly and nothing pulses.
var calm := false
var monitor: VBoxContainer
var banner: PanelContainer
var banner_text: Label
var banner_action: Button
var desk: Control
var tasks: HBoxContainer
var menu: PanelContainer
var alert: PanelContainer
var bell: Button
var audio: Button
var clock: Label
var profile: Button
var inbox: Button
var shortcuts: GridContainer
var windows := {}
var running := {}
## Taskbar label of each window (applications have a longer title than their key).
var labels := {}
## Windows that host a station application (mission workstation, operations centre).
const APPS = ["mission","ops"]
var focused := ""
var messages := []
var mail_list: VBoxContainer
var letter: VBoxContainer
var output: RichTextLabel
var command: LineEdit
var history: Array[String] = []
var step := 0
var tick := 0.0

func _ready() -> void:
	px = clampi(px,14,24)
	_tint()
	if done: unlocked = true
	_track_alert()
	_make_messages()
	desk = Control.new()
	add_child(desk)
	desk.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	desk.offset_top = 40
	desk.offset_bottom = -BANNER
	desk.clip_contents = true
	_scrim()
	_monitor()
	_shortcuts()
	_panel()
	_banner()
	_build_notification()
	_menu()
	desk.resized.connect(_fit)
	desk.gui_input.connect(_desk_input)
	resized.connect(_place_alert)
	_context_menu()
	_fit()
	open_window("Terminal")
	open_window("Messagerie")
	if _pending() and not session.get("dismissed",false):
		_show_alert()
		alert.get_node("Contents/OpenAlert").call_deferred("grab_focus")

## A new mission brings a new alert: forget that the previous one was dismissed or seen.
func _track_alert() -> void:
	if session.get("alert_for","") != str(mission.code):
		session.erase("dismissed")
		session.erase("seen")
		session.alert_for = str(mission.code)

func _pending() -> bool:
	return not done and not active

func _process(delta: float) -> void:
	tick += delta
	if tick >= 1:
		tick = 0
		clock.text = Time.get_time_string_from_system().left(5)

func _panel() -> void:
	var bar := S.surface(0,Color("#0c1223fa"),Color.TRANSPARENT)
	bar.name = "TopBar"
	top = bar
	add_child(bar)
	bar.set_anchors_and_offsets_preset(PRESET_TOP_WIDE)
	bar.offset_bottom = 40
	var line := S.row(6)
	bar.add_child(line)
	line.add_child(S.text(" ",6))
	var brand := S.button("GHOST OS",_toggle_menu,"logo",17)
	brand.icon = S.icon("logo",26)
	brand.add_theme_font_override("font",S.BOLD)
	brand.tooltip_text = "GHOST/OS "+version
	line.add_child(brand)
	line.add_child(S.text("│",16,S.MUTED))
	line.add_child(S.button("Applications ▾",_toggle_menu))
	# The taskbar scrolls instead of pushing the clock off screen when many windows are open.
	var strip := ScrollContainer.new()
	strip.size_flags_horizontal = SIZE_EXPAND_FILL
	strip.vertical_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	strip.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_SHOW_NEVER
	line.add_child(strip)
	tasks = S.row(2)
	tasks.size_flags_vertical = SIZE_EXPAND_FILL
	strip.add_child(tasks)
	var net := S.button("",func(): open_window("Fichiers"),"wifi")
	net.tooltip_text = "Simulation locale · Consulter le périmètre"
	line.add_child(net)
	audio = S.button("",_mute,"silence" if muted else "audio")
	audio.tooltip_text = "Activer ou couper le son"
	line.add_child(audio)
	inbox = S.button("",func(): open_window("Messagerie"),"mail",13)
	line.add_child(inbox)
	bell = S.button("",_notifications,"bell",13)
	bell.tooltip_text = "Centre d’alertes"
	line.add_child(bell)
	clock = S.text(Time.get_time_string_from_system().left(5),16)
	line.add_child(clock)
	line.add_child(S.text("│",16,S.MUTED))
	profile = S.button(user,_toggle_power)
	profile.tooltip_text = "Session · "+level
	profile.icon = _badge(S.AMBER)
	line.add_child(profile)
	line.add_child(S.text(" ",5))
	_badges()

func _badge(color: Color) -> Texture2D:
	var image := Image.new()
	var svg := '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" width="24" height="24"><circle cx="12" cy="12" r="10" fill="#101728" stroke="#%s" stroke-width="1.5"/><path d="M9 7v10M9 13l6-6m-5 5 5 5" stroke="#%s" stroke-width="1.7"/></svg>' % [color.to_html(false),color.to_html(false)]
	image.load_svg_from_string(svg)
	return ImageTexture.create_from_image(image)

func sync_settings(new_level: String, silent: bool) -> void:
	level = new_level
	profile.tooltip_text = "Session · "+level
	muted = silent
	audio.icon = S.icon("silence" if muted else "audio",18)
	if windows.has("Fichiers"):
		var label = windows.Fichiers.find_child("FileLevel",true,false)
		if label: label.text = "Dossier local · "+level

func _mute() -> void:
	muted = not muted
	audio.icon = S.icon("silence" if muted else "audio",18)
	requested.emit("sound")

func _badges() -> void:
	bell.text = "1" if _pending() and not session.get("seen",false) else ""
	bell.add_theme_color_override("font_color",S.CORAL)
	var unread := 0
	for msg in messages:
		if not session.has(msg.subject): unread += 1
	inbox.text = str(unread) if unread else ""
	inbox.add_theme_color_override("font_color",S.MINT)
	inbox.tooltip_text = "Messagerie · %d non lu(s)" % unread

func _shortcuts() -> void:
	shortcuts = GridContainer.new()
	shortcuts.columns = 1
	shortcuts.add_theme_constant_override("v_separation",9)
	shortcuts.add_theme_constant_override("h_separation",6)
	shortcuts.position = Vector2(8,18)
	desk.add_child(shortcuts)
	for key in SHORTCUTS:
		var b := S.button(key,_launch.bind(key),"",14)
		b.name = key
		b.icon = S.icon(key,39)
		b.icon_alignment = HORIZONTAL_ALIGNMENT_CENTER
		b.vertical_icon_alignment = VERTICAL_ALIGNMENT_TOP
		b.add_theme_constant_override("v_separation",4)
		b.add_theme_color_override("font_shadow_color",Color.BLACK)
		b.add_theme_constant_override("shadow_offset_y",2)
		b.add_theme_color_override("font_outline_color",Color("#05080fe6"))
		b.add_theme_constant_override("outline_size",5)
		b.add_theme_font_override("font",S.BOLD)
		# A dark plate behind every icon keeps its label readable on any part of the wallpaper.
		for state in [["normal",Color("#080d19b8"),Color("#58667d55")],["hover",Color("#1a2740e6"),S.MINT],["pressed",Color("#1a2740e6"),S.AMBER]]:
			var plate := S.box(state[1],state[2],6,8)
			plate.content_margin_top = 3
			plate.content_margin_bottom = 3
			b.add_theme_stylebox_override(state[0],plate)
		b.custom_minimum_size = Vector2(104,75)
		shortcuts.add_child(b)

func _menu() -> void:
	menu = S.surface(8)
	add_child(menu)
	menu.name = "Applications"
	menu.position = Vector2(10,44)
	menu.custom_minimum_size.x = 330
	var col := S.column(3)
	menu.add_child(col)
	# Two columns keep the menu on screen at 1008 × 602 even with every tool listed.
	for group in [SHORTCUTS,TOOLS]:
		var grid := GridContainer.new()
		grid.columns = 2
		grid.add_theme_constant_override("h_separation",4)
		grid.add_theme_constant_override("v_separation",2)
		col.add_child(grid)
		for key in group:
			var b := S.button(key,_launch.bind(key),key)
			b.name = "Menu"+key
			b.alignment = HORIZONTAL_ALIGNMENT_LEFT
			b.size_flags_horizontal = SIZE_EXPAND_FILL
			grid.add_child(b)
		col.add_child(HSeparator.new())
	col.add_child(S.button("Mode concentration",_continue))
	if unlocked:
		col.add_child(S.button("Labo libre",_go.bind("lab")))
		col.add_child(S.button("Règles de détection",_go.bind("rules")))
	col.add_child(S.button("Ranger les fenêtres",_arrange))
	menu.hide()
	_power_menu()

var power: PanelContainer

## The session menu under the operator's name: lock, restart, shut down, like any computer.
func _power_menu() -> void:
	power = S.surface(8)
	add_child(power)
	power.name = "Session"
	power.custom_minimum_size.x = 230
	var col := S.column(3)
	power.add_child(col)
	col.add_child(S.text(user+" · "+level,14,S.MUTED))
	col.add_child(HSeparator.new())
	for item in [["Paramètres","settings"],["Verrouiller","lock"],["Redémarrer","restart"],["Éteindre","shutdown"]]:
		var b := S.button(item[0],_go_power.bind(item[1]))
		b.name = item[1]
		b.alignment = HORIZONTAL_ALIGNMENT_LEFT
		col.add_child(b)
	power.hide()

func _go_power(route: String) -> void:
	power.hide()
	requested.emit(route)

func _toggle_power() -> void:
	menu.hide()
	power.visible = not power.visible
	if power.visible:
		power.reset_size()
		power.position = Vector2(size.x-power.size.x-8,44)
		power.get_child(0).get_child(2).grab_focus()

func _go(route: String) -> void:
	menu.hide()
	requested.emit(route)

func _launch(key: String) -> void:
	menu.hide()
	match key:
		"Missions": _go("missions")
		"Enquête" when unlocked: _go("board")
		"Alertes": _notifications()
		_: open_window(key)

func _toggle_menu() -> void:
	power.hide()
	menu.visible = not menu.visible
	if menu.visible: menu.get_child(0).get_child(0).get_child(0).grab_focus()

## Darkens the wallpaper: a light veil everywhere, stronger behind the icons on the left and behind the banner.
func _scrim() -> void:
	var veil := ColorRect.new()
	veil.name = "Veil"
	veil.color = Color("#04070e59")
	veil.mouse_filter = MOUSE_FILTER_IGNORE
	add_child(veil)
	move_child(veil,1)
	veil.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	for spec in [[Vector2(0,.5),Vector2(1,.5),PRESET_LEFT_WIDE,190],[Vector2(.5,1),Vector2(.5,0),PRESET_BOTTOM_WIDE,140]]:
		var shade := TextureRect.new()
		var gradient := Gradient.new()
		gradient.set_color(0,Color("#04070ed0"))
		gradient.set_color(1,Color("#04070e00"))
		var texture := GradientTexture2D.new()
		texture.gradient = gradient
		texture.fill_from = spec[0]
		texture.fill_to = spec[1]
		shade.texture = texture
		shade.stretch_mode = TextureRect.STRETCH_SCALE
		shade.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		shade.mouse_filter = MOUSE_FILTER_IGNORE
		add_child(shade)
		move_child(shade,2)
		shade.set_anchors_and_offsets_preset(spec[2])
		if spec[2] == PRESET_LEFT_WIDE: shade.offset_right = spec[3]
		else: shade.offset_top = -spec[3]

func _monitor() -> void:
	monitor = Monitor.new()
	monitor.name = "Moniteur"
	monitor.calm = calm
	monitor.pending = _pending()
	monitor.done = done
	monitor.site = mission.site
	monitor.custom_minimum_size.x = 270
	monitor.mouse_filter = MOUSE_FILTER_IGNORE
	desk.add_child(monitor)

func _place_monitor(compact: bool) -> void:
	if not is_instance_valid(monitor): return
	monitor.compact = compact
	monitor.visible = desk.size.x >= 1100
	monitor.reset_size()
	monitor.size.x = 270
	monitor.position = Vector2(desk.size.x-monitor.size.x-16,desk.size.y-monitor.get_combined_minimum_size().y-12)

## Always on top of the windows: what to do now, and a button that does it.
func _banner() -> void:
	banner = S.surface(0,Color("#0c1223f5"),Color.TRANSPARENT)
	banner.name = "NextStep"
	var frame := S.box(Color("#0c1223f5"),S.EDGE,0,0)
	frame.border_width_left = 0
	frame.border_width_right = 0
	frame.border_width_bottom = 0
	banner.add_theme_stylebox_override("panel",frame)
	add_child(banner)
	banner.set_anchors_and_offsets_preset(PRESET_BOTTOM_WIDE)
	banner.offset_top = -BANNER
	var margin := MarginContainer.new()
	for side in ["left","right"]: margin.add_theme_constant_override("margin_"+side,16)
	banner.add_child(margin)
	var line := S.row(12)
	margin.add_child(line)
	var mark := TextureRect.new()
	mark.texture = S.icon("target",22)
	mark.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	line.add_child(mark)
	var tag := S.text("PROCHAINE ÉTAPE",13,S.AMBER,true)
	tag.size_flags_vertical = SIZE_SHRINK_CENTER
	line.add_child(tag)
	banner_text = S.text("",15,S.INK)
	banner_text.name = "NextStepText"
	banner_text.size_flags_horizontal = SIZE_EXPAND_FILL
	banner_text.size_flags_vertical = SIZE_SHRINK_CENTER
	banner_text.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	banner_text.clip_text = true
	line.add_child(banner_text)
	banner_action = S.button("",_continue,"",14,true)
	banner_action.name = "NextStepAction"
	banner_action.size_flags_vertical = SIZE_SHRINK_CENTER
	line.add_child(banner_action)
	_update_banner()

func next_step() -> String:
	if not objective.is_empty(): return objective
	if active: return "Reprends %s là où tu t’es arrêté : tes preuves t’attendent." % mission.code
	if done: return "Toutes les opérations sont traitées : revois-les dans le Miroir ou rejoue-les en Expert."
	return "Ouvre l’alerte %s · %s, puis lis le mandat avant d’enquêter." % [mission.code, mission.client]

func _update_banner() -> void:
	banner_text.text = next_step()
	banner_text.tooltip_text = banner_text.text
	banner_action.text = "  Terminal  ›  " if finale else "  Reprendre  ›  " if active else "  Missions  ›  " if done else "  Ouvrir l’alerte  ›  "

func _build_notification() -> void:
	alert = S.surface(13)
	alert.name = "Notification"
	var frame := S.box(Color("#131827fc"),S.EDGE,13,7)
	frame.border_width_left = 5
	frame.border_color = S.CORAL
	frame.border_width_right = 0
	frame.border_width_top = 0
	frame.border_width_bottom = 0
	alert.add_theme_stylebox_override("panel",frame)
	alert.custom_minimum_size.x = 325
	add_child(alert)
	var col := S.column(7)
	col.name = "Contents"
	alert.add_child(col)
	var head := S.row()
	col.add_child(head)
	var badge := TextureRect.new()
	badge.texture = S.icon("warning",21)
	badge.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	head.add_child(badge)
	var heading := S.text("",17,S.INK,true)
	heading.name = "AlertHeading"
	head.add_child(heading)
	head.add_child(S.spacer())
	var dismiss := S.button("",_dismiss,"close")
	dismiss.tooltip_text = "Masquer la notification"
	head.add_child(dismiss)
	var where := S.text("",15)
	where.name = "AlertWhere"
	col.add_child(where)
	var what := S.text("",15,S.MUTED,false,true)
	what.name = "AlertWhat"
	col.add_child(what)
	_alert_texts()
	var go := S.button(" Ouvrir l’alerte  → ",_continue,"",15,true)
	go.name = "OpenAlert"
	go.size_flags_horizontal = SIZE_SHRINK_BEGIN
	col.add_child(go)
	alert.hide()

func _alert_texts() -> void:
	alert.find_child("AlertHeading",true,false).text = "Alerte "+str(mission.severity).to_lower()
	alert.find_child("AlertWhere",true,false).text = "%s · %s · %s" % [mission.code, mission.client, mission.site]
	alert.find_child("AlertWhat",true,false).text = str(mission.alert)

func _dismiss() -> void:
	session.dismissed = true
	alert.hide()
	_place_alert()

## The alert card sits bottom-right above the banner, like a system notification, so it never covers a window's
## buttons; it folds into the bell after a while.
func _place_alert() -> void:
	if not is_instance_valid(alert): return
	alert.reset_size()
	var high := alert.get_combined_minimum_size().y
	var base := BANNER if not is_instance_valid(banner) or banner.visible else 0
	alert.position = Vector2(size.x-maxf(325,alert.size.x)-16,size.y-base-high-12)
	if is_instance_valid(toasts):
		toasts.offset_bottom = -base-12-(high+10 if alert.visible else 0)
		toasts.offset_top = toasts.offset_bottom-360

func _show_alert() -> void:
	alert.show()
	_place_alert()
	call_deferred("_place_alert")
	var shown_at := Time.get_ticks_msec()
	alert.set_meta("shown",shown_at)
	get_tree().create_timer(25.0).timeout.connect(func():
		if is_instance_valid(alert) and alert.visible and alert.get_meta("shown",0) == shown_at: _dismiss())

func _notifications() -> void:
	_dismiss()
	session.seen = true
	_badges()
	open_window("Alertes")

func _continue() -> void:
	_dismiss()
	session.seen = true
	_badges()
	if finale:
		open_window("Terminal")
		return
	_go("missions" if done and not active else "continue")

func _initial(key: String) -> Rect2:
	var area := desk.size
	var f := float(px-16)
	match key:
		"Messagerie":
			var y := maxf(10,area.y*.128-maxf(0,f)*10)
			var room := area.y - y - maxf(185+f*8,area.y*.215) - 26
			return Rect2(maxf(120,area.x*.113),y,minf(area.x-128,maxf(695+f*22,area.x*.49)),minf(maxf(290,room),maxf(345+f*17,area.y*.49)))
		"Terminal":
			var high := maxf(185+f*8,area.y*.215)
			var top := _initial("Messagerie").end.y + 14
			return Rect2(area.x*.245,minf(area.y-high-8,maxf(top,area.y*.653)),maxf(556,area.x*.41),high)
		"Intranet":
			return Rect2(area.x*.16,area.y*.05,minf(area.x*.66,960),area.y*.86)
		"Bloc-notes":
			return Rect2(area.x*.52,area.y*.08,minf(area.x*.36,520),minf(area.y*.7,460))
		"SIEM","Réseau","Fichiers","Cours","Paramètres":
			return Rect2(area.x*.12,area.y*.05,minf(area.x*.74,1100),area.y*.86)
		"Tâches":
			return Rect2(area.x*.22,area.y*.14,minf(area.x*.56,700),minf(area.y*.66,440))
		_:
			return Rect2(area.x*.30,area.y*.22,540,320)

func _fit() -> void:
	if not is_instance_valid(alert): return
	var compact := desk.size.y < 620
	if not shortcuts.has_meta("compact") or shortcuts.get_meta("compact") != compact:
		shortcuts.set_meta("compact",compact)
		shortcuts.add_theme_constant_override("v_separation",3 if compact else 9)
		shortcuts.position.y = 8 if compact else 18
		for shortcut in shortcuts.get_children():
			shortcut.icon = S.icon(str(shortcut.name),30 if compact else 39)
			shortcut.custom_minimum_size.y = 64 if compact else 75
		shortcuts.reset_size()
	# A short screen puts the icons on two columns instead of pushing the last ones off the desk.
	shortcuts.columns = 1
	shortcuts.reset_size()
	if shortcuts.get_combined_minimum_size().y + shortcuts.position.y > desk.size.y:
		shortcuts.columns = 2
		shortcuts.reset_size()
	_place_alert()
	_place_monitor(compact)
	for key in windows:
		var w = windows[key]
		if not w.has_meta("moved") and not w.expanded:
			var start := _initial(key)
			w.position = start.position
			w.size = start.size
		w.fit()

func _arrange() -> void:
	menu.hide()
	if not full.is_empty(): toggle_fullscreen(full)
	for w in windows.values():
		w.expanded = false
		if w.has_meta("moved"): w.remove_meta("moved")
	_fit()

func open_window(key: String) -> void:
	if windows.has(key):
		_raise(key)
		return
	var window := DeskWindow.new()
	var content: Control = null
	if factory.is_valid(): content = factory.call(key)
	if content == null:
		match key:
			"Messagerie": content = _mail()
			"Terminal": content = _terminal()
			_: content = _dossier(key)
	desk.add_child(window)
	window.configure(key,content,_initial(key))
	window.minimized.connect(_minimize.bind(key))
	window.closed.connect(_close.bind(key))
	window.fullscreen.connect(toggle_fullscreen.bind(key))
	windows[key] = window
	var task := S.button(key,_task.bind(key),"mail" if key=="Messagerie" else key,14)
	task.name = key
	task.tooltip_text = key
	running[key] = task
	tasks.add_child(task)
	window.fit()
	_raise(key)

## Opens a station application in a desktop window, or swaps the screen of the one already open.
func open_app(key: String, title: String, glyph: String, content: Control) -> void:
	menu.hide()
	_dismiss()
	labels[key] = title
	if windows.has(key):
		windows[key].set_content(content,title)
		running[key].icon = S.icon(glyph,18)
		_raise(key)
		return
	var window := DeskWindow.new()
	window.minimum = Vector2(640,420)
	desk.add_child(window)
	window.configure(title,content,Rect2(Vector2(24,16),desk.size*Vector2(.9,.9)),key,glyph)
	window.expanded = true
	window.restore = Rect2(Vector2(40,24),(desk.size*Vector2(.82,.86)).max(window.minimum))
	window.minimized.connect(_minimize.bind(key))
	window.closed.connect(_close.bind(key))
	window.fullscreen.connect(toggle_fullscreen.bind(key))
	windows[key] = window
	var task := S.button(title,_task.bind(key),glyph,14)
	task.name = key
	task.tooltip_text = title
	running[key] = task
	tasks.add_child(task)
	window.fit()
	_raise(key)

## The station screen in the focused application window, if any.
func focused_app() -> Control:
	if focused in APPS and windows.has(focused): return windows[focused].content
	return null

## Closes the focused application window (the screen asked to go back to the desktop).
func close_focused_app() -> void:
	if focused in APPS and windows.has(focused):
		_close(focused)
		return
	# The button that asked may sit in an application window that is not the focused one: close the topmost.
	for i in range(desk.get_child_count()-1,-1,-1):
		var n := str(desk.get_child(i).name)
		if n in APPS and windows.has(n):
			_close(n)
			return

func has_app(key: String) -> bool:
	return windows.has(key)

## New profile state after a mission or a setting: banner, alert, messages and indicators follow.
func _tint() -> void:
	var paper := get_node_or_null("Wallpaper")
	if not paper: return
	paper.modulate = tint
	if paper.get_meta("source","") != background and ResourceLoader.exists(background):
		paper.texture = load(background)
		paper.set_meta("source",background)

func refresh(state: Dictionary) -> void:
	for k in state: set(k,state[k])
	_tint()
	if is_instance_valid(profile): profile.text = user
	if done: unlocked = true
	_track_alert()
	_make_messages()
	_update_banner()
	monitor.site = mission.site
	monitor.set_state(_pending(),done)
	if windows.has("Messagerie"): _read(clampi(session.get("letter",0),0,messages.size()-1))
	_alert_texts()
	var want: bool = _pending() and not session.get("dismissed",false)
	if want and not alert.visible: _show_alert()
	elif not want: alert.hide()
	_place_alert()
	_badges()

func _raise(key: String) -> void:
	if not full.is_empty() and full != key: toggle_fullscreen(full)
	var window = windows[key]
	window.show()
	desk.move_child(window,-1)
	focused = key
	_highlight()
	var content = window.content
	if is_instance_valid(command) and content.is_ancestor_of(command): command.grab_focus()
	elif content.has_method("Focus"): content.call("Focus")
	elif is_instance_valid(command) and command.has_focus(): command.release_focus()

func _highlight() -> void:
	for key in running:
		var style := S.box(S.CLEAR,S.CLEAR,6,0)
		if key == focused:
			style.border_color = S.AMBER
			style.border_width_bottom = 3
		running[key].add_theme_stylebox_override("normal",style)
		running[key].text = labels.get(key,key) if running.size() <= 3 or key == focused else ""

func _task(key: String) -> void:
	if focused == key: _minimize(key)
	else: _raise(key)

func _minimize(key: String) -> void:
	if full == key: toggle_fullscreen(key)
	windows[key].hide()
	focused = ""
	for i in range(desk.get_child_count()-1,0,-1):
		var other = desk.get_child(i)
		if other.visible and windows.has(str(other.name)):
			focused = str(other.name)
			break
	_highlight()

func _close(key: String) -> void:
	if full == key: toggle_fullscreen(key)
	_minimize(key)
	if key in APPS: requested.emit("closed:"+key)
	var w = windows[key]
	desk.remove_child(w)
	w.queue_free()
	windows.erase(key)
	var task = running[key]
	tasks.remove_child(task)
	task.queue_free()
	running.erase(key)
	_highlight()

func _input(event: InputEvent) -> void:
	if not is_visible_in_tree() or not is_instance_valid(menu): return
	if event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_LEFT:
		var point: Vector2 = event.position
		if menu.visible:
			if menu.get_global_rect().has_point(point): return
			if point.y > 40: menu.hide()
		if alert.visible and alert.get_global_rect().has_point(point): return
		for i in range(desk.get_child_count()-1,0,-1):
			var window = desk.get_child(i)
			if window.visible and windows.has(str(window.name)) and window.get_global_rect().has_point(point):
				_raise(str(window.name))
				return

func _unhandled_key_input(event: InputEvent) -> void:
	if event is not InputEventKey or not event.pressed or event.echo: return
	if event.keycode == KEY_F11 and windows.has(focused): toggle_fullscreen(focused)
	elif event.keycode == KEY_ESCAPE:
		if not full.is_empty(): toggle_fullscreen(full)
		elif menu.visible: menu.hide()
		elif alert.visible: _dismiss()
		elif not focused.is_empty(): _minimize(focused)
		else: return
	elif event.alt_pressed and event.keycode == KEY_TAB: cycle(-1 if event.shift_pressed else 1)
	elif event.meta_pressed and event.keycode in [KEY_LEFT,KEY_RIGHT,KEY_UP,KEY_DOWN] and windows.has(focused):
		windows[focused].snap({KEY_LEFT:"left",KEY_RIGHT:"right",KEY_UP:"max",KEY_DOWN:"restore"}[event.keycode])
	elif event.alt_pressed and event.keycode == KEY_M: _launch("Messagerie")
	elif event.alt_pressed and event.keycode == KEY_T: _launch("Terminal")
	elif event.alt_pressed and event.keycode == KEY_A: _notifications()
	else: return
	accept_event()

## Alt+Tab: brings the next visible (or minimized) window to the front and names it briefly.
func cycle(direction := 1) -> void:
	var keys: Array = []
	for i in range(desk.get_child_count()-1,-1,-1):
		var n := str(desk.get_child(i).name)
		if windows.has(n): keys.append(n)
	if keys.is_empty(): return
	var at := keys.find(focused)
	var next: String = keys[posmod(at + direction, keys.size())] if at >= 0 else keys[0]
	if keys.size() > 1 and next == focused: next = keys[1]
	_raise(next)
	notify(labels.get(next,next),"Alt+Tab pour passer à la fenêtre suivante","",1.2)

var toasts: VBoxContainer

## A notification in the top-right corner, like a real desktop: a title, a line, and it fades after a few seconds.
func notify(title: String, body: String, glyph := "", seconds := 5.0) -> void:
	if not is_instance_valid(toasts):
		# Bottom-right, above the next-step banner, like the notifications of a desktop system.
		toasts = S.column(8)
		toasts.name = "Toasts"
		toasts.mouse_filter = MOUSE_FILTER_IGNORE
		toasts.alignment = BoxContainer.ALIGNMENT_END
		add_child(toasts)
		toasts.set_anchors_preset(PRESET_BOTTOM_RIGHT)
		toasts.offset_left = -356
		toasts.offset_right = -16
		toasts.offset_top = -BANNER-12-360
		toasts.offset_bottom = -BANNER-12
		toasts.grow_vertical = GROW_DIRECTION_BEGIN
		_place_alert()
	var card := S.surface(12,Color("#101828f2"),S.AMBER if glyph == "" else S.MINT)
	card.mouse_filter = MOUSE_FILTER_IGNORE
	var row := S.row(10)
	card.add_child(row)
	if not glyph.is_empty():
		var mark := TextureRect.new()
		mark.texture = S.icon(glyph,24)
		mark.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
		row.add_child(mark)
	var col := S.column(2)
	col.size_flags_horizontal = SIZE_EXPAND_FILL
	row.add_child(col)
	col.add_child(S.text(title,15,S.INK,true,true))
	if not body.is_empty(): col.add_child(S.text(body,13,S.MUTED,false,true))
	toasts.add_child(card)
	while toasts.get_child_count() > 4: toasts.get_child(0).free()
	var tween := card.create_tween()
	tween.tween_interval(seconds)
	tween.tween_property(card,"modulate:a",0.0,0.4)
	tween.tween_callback(card.queue_free)

func _make_messages() -> void:
	var subject := "Première garde"
	var body := "Bienvenue, Kay.\n\nUne alerte vient de tomber chez %s : %s." % [mission.client, mission.alert]
	if unlocked:
		subject = "Nouvelle alerte · " + str(mission.code)
		body = "Kay, une nouvelle alerte tombe chez %s : %s.\n\nLe mandat t’attend dans le dossier %s." % [mission.client, mission.alert, mission.code]
	if active:
		subject = "Relève de garde"
		body = "Kay, " + mission.code + " est en pause. Reprends le dossier pour retrouver tes preuves et ton objectif en cours."
	elif done:
		subject = "Mission terminée"
		body = "Bien joué, Kay. Toutes les opérations sont traitées : revois-les dans le Miroir ou prends une Garde de nuit, depuis Missions."
	messages = [
		{"sender":"Echo","subject":subject,"time":"01:26","body":body,"color":S.MINT},
		{"sender":"Mira","subject":"Infrastructure","time":"00:43","body":"Le client %s nous mandate sur %s. Notre mandat se limite à ses journaux et aux mesures de confinement autorisées." % [mission.client, mission.site],"color":S.AMBER},
		{"sender":"Sam","subject":"Accès temporaire","time":"00:17","body":"Le terminal du bureau reste local. Ouvre le dossier de mission pour rejoindre le poste d’analyse et consulter les preuves.","color":Color("#c491ff")}
	]

func _mail() -> Control:
	var split := S.row(0)
	var rail := S.surface(10,Color("#151e31"),S.CLEAR)
	rail.custom_minimum_size.x = 214
	split.add_child(rail)
	mail_list = S.column(5)
	rail.add_child(mail_list)
	var main := S.surface(18,S.CLEAR,S.CLEAR)
	main.size_flags_horizontal = SIZE_EXPAND_FILL
	split.add_child(main)
	var scroll := ScrollContainer.new()
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	scroll.follow_focus = true
	main.add_child(scroll)
	letter = S.column(11)
	letter.size_flags_horizontal = SIZE_EXPAND_FILL
	letter.size_flags_vertical = SIZE_EXPAND_FILL
	scroll.add_child(letter)
	_read(clampi(session.get("letter",0),0,messages.size()-1) if session.get("brief") == messages[0].subject else 0)
	return split

func _clear(parent: Control) -> void:
	for child in parent.get_children():
		parent.remove_child(child)
		child.queue_free()

func _read(index: int) -> void:
	var msg: Dictionary = messages[index]
	session.letter = index
	session.brief = messages[0].subject
	session[msg.subject] = true
	_badges()
	_clear(mail_list)
	_clear(letter)
	mail_list.add_child(S.text("Réception",17,S.INK,true))
	mail_list.add_child(HSeparator.new())
	for i in messages.size():
		var item: Dictionary = messages[i]
		var entry := S.button(item.sender+("  •" if not session.has(item.subject) else "")+"\n"+item.subject,_read.bind(i),item.sender,13)
		entry.icon = S.icon(item.sender,27)
		entry.alignment = HORIZONTAL_ALIGNMENT_LEFT
		entry.custom_minimum_size.y = 58
		if index == i:
			entry.add_theme_stylebox_override("normal",S.box(Color("#153644"),Color("#32777c"),6))
			entry.add_theme_color_override("font_color",S.MINT)
		mail_list.add_child(entry)
	var sender := S.row(12)
	var logo := TextureRect.new()
	logo.texture = S.icon(msg.sender,40)
	sender.add_child(logo)
	var details := S.column(0)
	details.add_child(S.text(msg.sender,px+3,msg.color,true))
	details.add_child(S.text(msg.time,13,S.MUTED))
	sender.add_child(details)
	letter.add_child(sender)
	letter.add_child(HSeparator.new())
	letter.add_child(S.text(msg.subject,px+7,S.INK,true,true))
	letter.add_child(S.text(msg.body,px,S.INK,false,true))
	var space := S.spacer()
	space.size_flags_vertical = SIZE_EXPAND_FILL
	letter.add_child(space)
	var action: String = "Reprendre "+mission.code if active else "Voir les missions" if done else "%s   %s" % [mission.code, mission.title]
	var file := S.button("  "+action+"    ›",_continue,"Fichiers",px)
	file.add_theme_stylebox_override("normal",S.box(Color("#182034"),S.EDGE,10))
	file.tooltip_text = "Reprendre la mission" if active else "Consulter les missions" if done else "Ouvrir l’alerte"
	letter.add_child(file)
	letter.get_parent().scroll_vertical = 0

func _dossier(key: String) -> Control:
	var pane := S.surface(17,S.CLEAR,S.CLEAR)
	var scroll := ScrollContainer.new()
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	scroll.follow_focus = true
	pane.add_child(scroll)
	var col := S.column(12)
	col.size_flags_horizontal = SIZE_EXPAND_FILL
	scroll.add_child(col)
	col.add_child(S.text("%s  /  %s" % [mission.code, str(mission.title).to_upper()],px,S.AMBER,true))
	match key:
		"Fichiers":
			var heading := S.text("Dossier local · "+level,px+3,S.INK,true)
			heading.name = "FileLevel"
			col.add_child(heading)
			col.add_child(S.button("Mandat · "+mission.client,_read_sender.bind(1),"Fichiers",px))
			col.add_child(S.button("Accès temporaire",_read_sender.bind(2),"mail",px))
			col.add_child(S.button("Pièces du dossier  ›",_continue,"Missions",px))
		"Alertes":
			col.add_child(S.text("Mission en cours" if active else "Incidents traités" if done else "Alerte "+str(mission.severity).to_lower(),px+3,S.MINT if done else S.CORAL,true))
			col.add_child(S.text("%s · %s\n%s" % [mission.client, mission.site, mission.alert],px,S.INK,false,true))
			col.add_child(S.button("Reprendre" if active else "Voir les missions" if done else "Ouvrir l’alerte",_continue,"",px,true))
		"Enquête":
			col.add_child(S.text("Tableau d’enquête",px+3,S.INK,true))
			col.add_child(S.text("Pendant l’enquête, épingle les anomalies. Le tableau complet se déverrouille après OP-01.",px,S.MUTED,false,true))
			col.add_child(S.button("Poursuivre "+mission.code,_continue,"",px,true))
	return pane

func _read_sender(index: int) -> void:
	open_window("Messagerie")
	_read(index)

func _terminal() -> Control:
	var shell := S.surface(10,Color("#070b15fa"),S.CLEAR)
	var stack := S.column(2)
	shell.add_child(stack)
	output = RichTextLabel.new()
	output.scroll_following = true
	output.selection_enabled = true
	output.size_flags_vertical = SIZE_EXPAND_FILL
	output.add_theme_font_override("normal_font",S.FONT)
	output.add_theme_font_size_override("normal_font_size",px)
	output.add_theme_color_override("default_color",S.INK)
	stack.add_child(output)
	output.add_text("GHOST/OS  4.2\n")
	for status in ["Session locale","Journaux synchronisés"]:
		output.push_color(Color("#91ef8f"))
		output.add_text("[ OK ] ")
		output.pop()
		output.add_text(status+"\n")
	var prompt := S.row(5)
	stack.add_child(prompt)
	prompt.add_child(S.text("kay@ghost:~$",px,S.MINT))
	command = LineEdit.new()
	command.max_length = 100
	command.placeholder_text = "aide"
	command.size_flags_horizontal = SIZE_EXPAND_FILL
	command.keep_editing_on_text_submit = true
	command.add_theme_font_override("font",S.FONT)
	command.add_theme_font_size_override("font_size",px)
	command.add_theme_color_override("caret_color",S.AMBER)
	command.add_theme_stylebox_override("normal",S.box(S.CLEAR))
	command.add_theme_stylebox_override("focus",S.box(S.CLEAR))
	command.text_submitted.connect(_submit)
	command.gui_input.connect(_history)
	prompt.add_child(command)
	return shell

func _history(event: InputEvent) -> void:
	if event is InputEventKey and event.pressed and event.keycode in [KEY_UP,KEY_DOWN]:
		step = clampi(step + (-1 if event.keycode==KEY_UP else 1),0,history.size())
		command.text = history[step] if step<history.size() else ""
		command.caret_column = command.text.length()
		command.accept_event()

# Commands are UI shortcuts only. No process execution, network or host file access.
func _submit(input: String) -> void:
	var value := input.strip_edges()
	command.clear()
	if value.is_empty(): return
	history.append(value)
	if history.size()>40: history.pop_front()
	step = history.size()
	if output.get_total_character_count() > 10000: output.clear()
	output.add_text("$ "+value+"\n")
	match value.to_lower():
		"help","aide": output.add_text("aide · whoami · date · ls · mail · alertes · mission · clear\n")
		"whoami": output.add_text("kay · "+level+"\n")
		"date": output.add_text(Time.get_datetime_string_from_system(false,true)+"\n")
		"ls": output.add_text("Mandat · Accès temporaire · "+mission.code+"\n")
		"clear","effacer": output.clear()
		"mission": _continue()
		"mail": open_window("Messagerie")
		"alertes": _notifications()
		_: output.add_text("Commande inconnue. Tape aide ou ouvre la mission pour accéder au terminal d’analyse.\n")

## Full screen: the window covers the whole screen, top bar and banner included; F11, Échap or the button again leave.
func toggle_fullscreen(key: String) -> void:
	if not windows.has(key): return
	var window = windows[key]
	var entering := full != key
	if not full.is_empty() and full != key: toggle_fullscreen(full)
	if entering:
		# Full screen is for focus: the alert folds into the bell.
		if alert.visible: _dismiss()
		full = key
		full_was_expanded = window.expanded
		if not window.expanded: window.toggle_maximize()
		window.show()
		desk.move_child(window,-1)
		focused = key
		_highlight()
	else:
		full = ""
	top.visible = full.is_empty()
	banner.visible = full.is_empty()
	desk.offset_top = 0 if entering else 40
	desk.offset_bottom = 0 if entering else -BANNER
	if not entering and not full_was_expanded and window.expanded: window.toggle_maximize()
	window.fit()
	_place_alert()
	if entering: notify("Plein écran","F11 ou Échap pour revenir au bureau.","",2.0)

## Right click on the desktop: what a desktop menu offers on a real computer.
func _context_menu() -> void:
	context = PopupMenu.new()
	context.name = "DesktopMenu"
	context.add_theme_stylebox_override("panel",S.box(Color("#101828f8"),S.EDGE,8,6))
	context.add_theme_stylebox_override("hover",S.box(Color("#1a2740"),S.AMBER,6,4))
	context.add_theme_color_override("font_color",S.INK)
	context.add_theme_color_override("font_hover_color",S.AMBER)
	context.add_theme_font_override("font",S.FONT)
	context.add_theme_font_size_override("font_size",15)
	add_child(context)
	for item in ["Changer le fond d’écran","Paramètres","Ouvrir un terminal","Ranger les fenêtres","Réduire toutes les fenêtres"]:
		context.add_item(item)
	context.id_pressed.connect(_context_pick)

func _desk_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_RIGHT:
		context.position = Vector2i(event.global_position)
		context.reset_size()
		context.popup()
		accept_event()

func _context_pick(id: int) -> void:
	match id:
		0: requested.emit("wallpaper")
		1: open_window("Paramètres")
		2: open_window("Terminal")
		3: _arrange()
		4:
			for key in windows.keys(): _minimize(key)
