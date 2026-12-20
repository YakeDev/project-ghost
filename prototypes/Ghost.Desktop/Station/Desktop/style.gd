extends RefCounted

const FONT = preload("res://assets/fonts/JetBrainsMono-Regular.ttf")
const BOLD = preload("res://assets/fonts/JetBrainsMono-Bold.ttf")
const INK = Color("#eef2fb")
const MUTED = Color("#b5c4d9")
const AMBER = Color("#ffb44d")
const MINT = Color("#61e5dc")
const CORAL = Color("#ff806e")
const PANEL = Color("#101728fa")
const EDGE = Color("#58667d")
const DARK = Color("#080d19")
const CLEAR = Color.TRANSPARENT
const ICONS = {
	"logo": '<path fill="#ffb44d" stroke="none" d="M2 3l10 6 10-6-2 13-8 6-8-6z"/><path fill="#101728" stroke="none" d="M5 9l6 4v3l-5-3zm14 0-6 4v3l5-3z"/>',
	# Desktop apps share one line style: 1.8 stroke, one accent per app, a faint tint of that accent as fill.
	"Missions": '<g stroke="#ffb44d" stroke-width="1.8"><circle cx="12" cy="12" r="8.5" fill="#ffb44d22"/><circle cx="12" cy="12" r="2.2"/><path d="M12 1v5m0 12v5M1 12h5m12 0h5"/></g>',
	"Terminal": '<g stroke="#61e5dc" stroke-width="1.8"><rect x="1.5" y="3.5" width="21" height="17" rx="2.5" fill="#61e5dc22"/><path d="M6 9l3.5 3L6 15m6 0h6"/></g>',
	"Fichiers": '<g stroke="#ffcd75" stroke-width="1.8"><path fill="#ffcd7522" d="M1.5 5.5h7l2 2.5h12v12h-21z"/><path d="M1.5 11h21"/></g>',
	"Messagerie": '<g stroke="#61e5dc" stroke-width="1.8"><rect x="1.5" y="4.5" width="21" height="15" rx="2" fill="#61e5dc22"/><path d="M2 6l10 8 10-8"/></g>',
	"Alertes": '<g stroke="#ff806e" stroke-width="1.8"><path fill="#ff806e22" d="M12 2l9 3-1 9q-2 5-8 8-6-3-8-8L3 5z"/><path d="M12 8v5m0 3v.1"/></g>',
	"Enquête": '<g stroke="#c491ff" stroke-width="1.8"><circle cx="12" cy="5" r="3" fill="#c491ff22"/><circle cx="5" cy="18" r="3" fill="#c491ff22"/><circle cx="19" cy="18" r="3" fill="#c491ff22"/><path d="M10.5 7.5l-4 8m7-8 4 8M8 18h8"/></g>',
	"target": '<g stroke="#ffb44d" stroke-width="2"><circle cx="12" cy="12" r="8"/><circle cx="12" cy="12" r="3"/></g>',
	"mail": '<rect x="1" y="4" width="22" height="16" rx="2"/><path d="M2 5l10 9L22 5"/>',
	"bell": '<path d="M4 17h16c-5-4 1-13-8-13S9 13 4 17zM10 20q2 3 4 0M12 2v2"/>',
	"audio": '<path d="M2 9h4l6-5v16l-6-5H2zM16 9q3 3 0 6m3-9q6 6 0 12"/>',
	"silence": '<path d="M2 9h4l6-5v16l-6-5H2zM16 9l6 6m0-6-6 6"/>',
	"wifi": '<path d="M2 9q10-10 20 0M5 12q7-7 14 0M8 15q4-4 8 0"/><circle cx="12" cy="19" r="1"/>',
	"warning": '<path stroke="#ff806e" fill="#ff806e" d="M12 2L1 21h22z"/><path stroke="#210c11" stroke-width="2" d="M12 9v5m0 3v.1"/>',
	"Echo": '<g stroke="#61e5dc"><path d="M12 1l10 6v10l-10 6-10-6V7zM6 11v3m3-5v7m3-10v12m3-10v8m3-6v4"/></g>',
	"Mira": '<path stroke="#ffb44d" d="M1 19l7-12 7 12H1m9-8 4-7 9 15h-8"/>',
	"Sam": '<path stroke="#c491ff" d="M12 1l10 6v10l-10 6-10-6V7zM2 7l10 6 10-6m-10 6v10"/>',
	"min": '<path d="M4 17h16"/>', "max": '<rect x="4" y="4" width="16" height="16"/>',
	"close": '<path d="M5 5l14 14M5 19L19 5"/>',
	"full": '<path d="M3 9V3h6M15 3h6v6M21 15v6h-6M9 21H3v-6"/>',
	"Paramètres": '<g stroke="#9fb3c8" stroke-width="1.8"><circle cx="12" cy="12" r="3.2" fill="#9fb3c822"/><path d="M12 2v3m0 14v3M2 12h3m14 0h3M4.9 4.9l2.1 2.1m10 10 2.1 2.1M4.9 19.1 7 17m10-10 2.1-2.1"/></g>',
	"Bloc-notes": '<g stroke="#ffcd75" stroke-width="1.8"><path fill="#ffcd7522" d="M5 2.5h10l4 4v15H5z"/><path d="M8 10h8M8 14h8M8 18h5"/></g>',
	"Tâches": '<g stroke="#61e5dc" stroke-width="1.8"><rect x="2" y="3" width="20" height="18" rx="2" fill="#61e5dc22"/><path d="M5 16l4-5 3 3 5-7 2 3"/></g>',
	"Cours": '<g stroke="#ffcd75" stroke-width="1.8"><path fill="#ffcd7522" d="M2 4.5q5-1.5 10 1.5 5-3 10-1.5v15q-5-1.5-10 1.5-5-3-10-1.5z"/><path d="M12 6v15"/></g>',
	"SIEM": '<g stroke="#ffb44d" stroke-width="1.8"><rect x="2" y="3" width="20" height="18" rx="2" fill="#ffb44d22"/><path d="M5 17V12m4 5V8m4 9v-6m4 6V6"/></g>',
	"Réseau": '<g stroke="#61e5dc" stroke-width="1.8"><circle cx="5" cy="12" r="2.5" fill="#61e5dc22"/><circle cx="19" cy="5" r="2.5" fill="#61e5dc22"/><circle cx="19" cy="19" r="2.5" fill="#61e5dc22"/><path d="M7.3 11l9.4-5M7.3 13l9.4 5"/></g>',
	"Intranet": '<g stroke="#c491ff" stroke-width="1.8"><circle cx="12" cy="12" r="9.5" fill="#c491ff22"/><path d="M2.5 12h19M12 2.5q-5 9.5 0 19m0-19q5 9.5 0 19"/></g>'
}

static func icon(key: String, px: int) -> Texture2D:
	var image := Image.new()
	var svg := '<svg xmlns="http://www.w3.org/2000/svg" width="%d" height="%d" viewBox="0 0 24 24" fill="none" stroke="#eaf1f7" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round">%s</svg>' % [px,px,ICONS.get(key,ICONS["Fichiers"])]
	if image.load_svg_from_string(svg) != OK: return null
	return ImageTexture.create_from_image(image)

static func box(fill: Color, edge: Color = CLEAR, pad := 0, radius := 5) -> StyleBoxFlat:
	var s := StyleBoxFlat.new()
	s.bg_color = fill
	s.border_color = edge
	s.set_border_width_all(1 if edge.a > 0 else 0)
	s.set_corner_radius_all(radius)
	s.set_content_margin_all(pad)
	return s

static func text(value: String, px: int, tint := INK, bold := false, wrap := false) -> Label:
	var l := Label.new()
	l.text = value
	l.add_theme_font_override("font", BOLD if bold else FONT)
	l.add_theme_font_size_override("font_size", px)
	l.add_theme_color_override("font_color", tint)
	l.mouse_filter = Control.MOUSE_FILTER_IGNORE
	if wrap:
		l.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		l.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	return l

static func button(label: String, action: Callable, glyph := "", px := 15, primary := false) -> Button:
	var b := Button.new()
	b.text = label
	b.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
	b.add_theme_font_override("font", BOLD if primary else FONT)
	b.add_theme_font_size_override("font_size", px)
	if not glyph.is_empty(): b.icon = icon(glyph, 18)
	b.add_theme_constant_override("h_separation", 8)
	for state in ["normal","hover","pressed","focus"]:
		var bg := (AMBER if state == "normal" else Color("#ffd08f")) if primary else (CLEAR if state == "normal" else Color("#30405adc"))
		b.add_theme_stylebox_override(state, box(CLEAR if state == "focus" else bg, MINT if state == "focus" else CLEAR, 6, 4))
		b.add_theme_color_override("font_color" if state == "normal" else "font_"+state+"_color", DARK if primary else INK)
	b.pressed.connect(action)
	return b

static func spacer() -> Control:
	var s := Control.new()
	s.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	s.mouse_filter = Control.MOUSE_FILTER_IGNORE
	return s

static func row(gap := 8) -> HBoxContainer:
	var r := HBoxContainer.new()
	r.add_theme_constant_override("separation",gap)
	return r

static func column(gap := 8) -> VBoxContainer:
	var c := VBoxContainer.new()
	c.add_theme_constant_override("separation",gap)
	return c

static func surface(pad := 12, fill := PANEL, border := EDGE) -> PanelContainer:
	var p := PanelContainer.new()
	p.add_theme_stylebox_override("panel",box(fill,border,pad))
	return p
