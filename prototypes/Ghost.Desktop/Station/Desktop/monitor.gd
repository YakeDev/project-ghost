extends VBoxContainer
## Live desktop indicators in the spirit of eDEX-UI: network, activity and an alert map.
## Every value is simulated locally for the story. Nothing reads the real machine or network.
const S = preload("res://Station/Desktop/style.gd")
const SAMPLES = 48

var pending := true
var done := false
var site := "kivu-gw"
var calm := false
var compact := false
var rng := RandomNumberGenerator.new()
var inbound: Array[float] = []
var outbound: Array[float] = []
var load_values := {"Processeur": .18, "Mémoire": .42, "Disque": .11}
var traffic_label: Label
var graph: Graph
var bars := {}
var map: AlertMap
var map_card: PanelContainer
var elapsed := 0.0
var burst := 0
var phase := 0.0

class Graph extends Control:
	var series: Array = []
	var colors: Array = []
	func _draw() -> void:
		var w := size.x
		var h := size.y
		for i in 4:
			var y := h * i / 3.0
			draw_line(Vector2(0, y), Vector2(w, y), Color("#58667d40"), 1)
		for k in series.size():
			var values: Array = series[k]
			if values.size() < 2: continue
			var points := PackedVector2Array()
			for i in values.size():
				points.append(Vector2(w * i / float(values.size() - 1), h - clampf(values[i], 0, 1) * (h - 2) - 1))
			var fill := PackedVector2Array(points)
			fill.append(Vector2(w, h))
			fill.append(Vector2(0, h))
			var tint: Color = colors[k]
			draw_colored_polygon(fill, Color(tint, .12))
			draw_polyline(points, tint, 1.6, true)

class Meter extends Control:
	var value := 0.0
	var tint := Color.WHITE
	func _draw() -> void:
		var cells := 24
		var gap := 2.0
		var cell := (size.x - gap * (cells - 1)) / cells
		for i in cells:
			var on := i < roundi(value * cells)
			draw_rect(Rect2(i * (cell + gap), 0, cell, size.y), tint if on else Color("#58667d40"))

class AlertMap extends Control:
	const S = preload("res://Station/Desktop/style.gd")
	var pending := true
	var done := false
	var pulse := 0.0
	var site := "kivu-gw"
	# Fictional sites of the GHOST network, in map coordinates (0..1).
	const SITES = [["GHOST", .30, .42], ["", .74, .58], ["relais", .52, .26], ["archive", .18, .74]]
	func _draw() -> void:
		var w := size.x
		var h := size.y
		for x in range(0, int(w), 14):
			for y in range(0, int(h), 14):
				draw_rect(Rect2(x, y, 1.5, 1.5), Color("#58667d70"))
		var home := Vector2(SITES[0][1] * w, SITES[0][2] * h)
		for spot in SITES.slice(1):
			draw_dashed_line(home, Vector2(spot[1] * w, spot[2] * h), Color("#61e5dc55"), 1, 4)
		for spot in SITES:
			var at := Vector2(spot[1] * w, spot[2] * h)
			var client: bool = spot[0] == ""
			var alarm := client and pending
			var tint := Color("#ff806e") if alarm else Color("#91ef8f") if client and done else Color("#61e5dc")
			if alarm:
				draw_circle(at, 5 + 9 * pulse, Color(tint, .45 * (1 - pulse)))
			draw_circle(at, 4.5, tint)
			draw_string(S.FONT, at + Vector2(8, -6), site if client else spot[0], HORIZONTAL_ALIGNMENT_LEFT, -1, 12, Color("#b5c4d9"))

func _ready() -> void:
	rng.seed = 4242
	add_theme_constant_override("separation", 8)
	for i in SAMPLES:
		inbound.append(_next_in())
		outbound.append(_next_out())

	var net := _card("RÉSEAU", "Trafic simulé · " + site)
	traffic_label = net[1]
	graph = Graph.new()
	graph.name = "NetworkGraph"
	graph.custom_minimum_size = Vector2(0, 54)
	graph.colors = [S.MINT, S.AMBER]
	net[0].add_child(graph)
	var legend := S.row(10)
	legend.add_child(S.text("● entrant", 11, S.MINT))
	legend.add_child(S.text("● sortant", 11, S.AMBER))
	net[0].add_child(legend)

	var act := _card("ACTIVITÉ", "Poste GHOST")
	for key in load_values:
		var line := S.row(8)
		var name_label := S.text(key, 12, S.MUTED)
		name_label.custom_minimum_size.x = 84
		line.add_child(name_label)
		var meter := Meter.new()
		meter.tint = S.MINT
		meter.custom_minimum_size = Vector2(0, 8)
		meter.size_flags_horizontal = SIZE_EXPAND_FILL
		meter.size_flags_vertical = SIZE_SHRINK_CENTER
		line.add_child(meter)
		var pct := S.text("", 12, S.INK)
		pct.custom_minimum_size.x = 38
		pct.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
		line.add_child(pct)
		act[0].add_child(line)
		bars[key] = [meter, pct]

	var alerts := _card("CARTE DES ALERTES", "1 site en alerte" if pending else "Aucune alerte")
	map_card = alerts[2]
	map = AlertMap.new()
	map.name = "AlertMap"
	map.custom_minimum_size = Vector2(0, 92)
	alerts[0].add_child(map)
	_refresh()

func _card(title: String, caption: String) -> Array:
	var card := S.surface(10, Color("#0a1020d0"), Color("#58667d80"))
	card.mouse_filter = MOUSE_FILTER_IGNORE
	add_child(card)
	var col := S.column(6)
	card.add_child(col)
	var head := S.row(8)
	head.add_child(S.text(title, 12, S.AMBER, true))
	head.add_child(S.spacer())
	var info := S.text(caption, 11, S.MUTED)
	head.add_child(info)
	col.add_child(head)
	return [col, info, card]

func _next_in() -> float:
	var base := .22 + .08 * sin(phase)
	# While the alert is open, suspicious traffic comes in waves of a few seconds.
	if pending and burst == 0 and rng.randf() < .12: burst = rng.randi_range(3, 6)
	if burst > 0:
		burst -= 1
		base += .25 + .08 * burst
	return clampf(base + rng.randf_range(-.05, .05), .02, 1)

func _next_out() -> float:
	return clampf(.12 + .05 * cos(phase * .7) + rng.randf_range(-.03, .03), .02, 1)

func set_state(is_pending: bool, is_done: bool) -> void:
	pending = is_pending
	done = is_done
	_refresh()

func _process(delta: float) -> void:
	elapsed += delta
	if map and pending and not calm:
		map.pulse = fmod(map.pulse + delta * .8, 1.0)
		map.queue_redraw()
	if elapsed < (2.0 if calm else .5): return
	elapsed = 0
	phase += .35
	inbound.pop_front()
	inbound.append(_next_in())
	outbound.pop_front()
	outbound.append(_next_out())
	for key in load_values:
		var target: float = load_values[key] + (rng.randf_range(-.06, .06))
		load_values[key] = clampf(target, .05, .9)
	if pending: load_values["Processeur"] = clampf(load_values["Processeur"] + .02, .05, .75)
	_refresh()

func _refresh() -> void:
	if not graph: return
	graph.series = [inbound, outbound]
	graph.queue_redraw()
	traffic_label.text = "%d kb/s · %s" % [roundi(inbound.back() * 900), site]
	for key in bars:
		bars[key][0].value = load_values[key]
		bars[key][0].tint = S.CORAL if load_values[key] > .7 else S.MINT
		bars[key][0].queue_redraw()
		bars[key][1].text = "%d %%" % roundi(load_values[key] * 100)
	map.pending = pending
	map.site = site
	map.done = done
	map.queue_redraw()
	map_card.visible = not compact
	var caption: Label = map_card.get_child(0).get_child(0).get_child(2)
	caption.text = "1 site en alerte" if pending else "Incident traité" if done else "Mission en cours"
