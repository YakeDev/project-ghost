extends SceneTree
## Run from the project directory with godot --headless --script res://Station/Desktop/test_desktop.gd
var failures: Array[String] = []
var routes: Array[String] = []

func _initialize() -> void:
	_exercise.call_deferred()

func check(ok: bool, reason: String) -> void:
	if not ok:
		failures.append(reason)
		push_error(reason)

func pointer(at: Vector2, pressed: bool, motion := false) -> void:
	var event: InputEventMouse
	if motion:
		event = InputEventMouseMotion.new()
	else:
		var click := InputEventMouseButton.new()
		click.button_index = MOUSE_BUTTON_LEFT
		click.pressed = pressed
		event = click
	event.position = at
	event.global_position = at
	event.button_mask = MOUSE_BUTTON_MASK_LEFT if pressed else 0
	root.push_input(event,true)

func _exercise() -> void:
	root.size = Vector2i(1366,768)
	var host := Control.new()
	root.add_child(host)
	var scene := preload("res://Station/Desktop/Desktop.tscn")
	for stage in ["first","active","done"]:
		var ui = scene.instantiate()
		ui.active = stage == "active"
		ui.done = stage == "done"
		ui.px = 24 if ui.done else 16
		ui.requested.connect(func(route: String): routes.append(route))
		host.size = Vector2(1366,768)
		host.add_child(ui)
		for i in 5: await process_frame
		var mail = ui.windows.Messagerie
		var shell = ui.windows.Terminal
		check(not mail.get_rect().intersects(shell.get_rect()),"initial windows overlap")
		check(ui.alert.visible == (stage == "first"),"alert state")
		check(ui.windows.size() == 2 and ui.inbox.text == "2","initial mail")
		# The next step stays visible above every window and leads to the same route as the alert.
		check(ui.banner.visible and ui.get_rect().encloses(ui.banner.get_rect()),"next step banner off screen")
		check(ui.banner.get_index() > ui.desk.get_index(),"next step banner under the windows")
		check(not ui.banner_text.text.is_empty(),"empty next step")
		for w in ui.windows.values():
			check(w.get_global_rect().end.y <= ui.banner.get_global_rect().position.y + 1,"window under the banner")
		ui.banner_action.pressed.emit()
		check(routes.pop_back() == ("missions" if ui.done else "continue"),"banner route")
		check(ui.monitor.visible and Rect2(Vector2.ZERO,ui.desk.size).encloses(ui.monitor.get_rect()),"monitor off screen")
		if ui.alert.visible:
			check(ui.get_rect().encloses(ui.alert.get_rect()),"alert off screen")
			ui.alert.get_node("Contents/OpenAlert").pressed.emit()
		else:
			ui._submit("mission")
		check(routes.pop_back() == ("missions" if ui.done else "continue"),"mission route")
		var start: Vector2 = mail.title_bar.get_global_rect().get_center()
		var origin: Vector2 = mail.position
		var offset := Vector2(66,32)
		pointer(start,false,true)
		pointer(start,true)
		pointer(start+offset,true,true)
		pointer(start+offset,false)
		check(mail.position.is_equal_approx(origin+offset),"title drag")
		ui._arrange()
		var item: Vector2 = ui.mail_list.get_child(3).get_global_rect().get_center()
		pointer(item,false,true)
		pointer(item,true)
		pointer(item,false)
		check(ui.inbox.text == "1" and ui.session.has("Infrastructure"),"read message")
		mail.title_bar.get_node("WindowMin").pressed.emit()
		check(not mail.visible and ui.focused == "Terminal","minimize")
		ui.running.Messagerie.pressed.emit()
		check(mail.visible,"restore")
		var before = mail.get_rect()
		mail.title_bar.get_node("WindowMax").pressed.emit()
		check(mail.expanded and mail.size == ui.desk.size,"maximize")
		mail.toggle_maximize()
		check(mail.get_rect().is_equal_approx(before),"unmaximize")
		# Snap: half screen left and right, back to the previous size.
		mail.snap("left")
		check(mail.position == Vector2.ZERO and is_equal_approx(mail.size.x,floorf(ui.desk.size.x/2)) and mail.size.y == ui.desk.size.y,"snap left")
		mail.snap("right")
		check(is_equal_approx(mail.get_rect().end.x,ui.desk.size.x),"snap right")
		mail.snap("restore")
		check(mail.get_rect().is_equal_approx(before),"snap restore")
		# Alt+Tab brings another window forward; a notification appears and stays on screen.
		var was: String = ui.focused
		ui.cycle()
		check(ui.focused != was and ui.windows.has(ui.focused),"Alt+Tab")
		ui.notify("Certification obtenue","T1 · Trieur d'alertes","Missions")
		for i in 2: await process_frame
		check(ui.toasts.get_child_count() >= 1 and ui.get_rect().encloses(ui.toasts.get_global_rect()),"notification off screen")
		# System tools open in their own windows from the Applications menu.
		for tool in ui.TOOLS:
			ui._launch(tool)
			check(ui.windows.has(tool) and ui.focused == tool,"tool "+tool)
		ui._submit("inconnue")
		check("Commande inconnue" in ui.output.get_parsed_text(),"terminal local")
		ui._submit("alertes")
		check(ui.bell.text == "" and ui.focused == "Alertes","alerts")
		ui._launch("Fichiers")
		ui.sync_settings("Expert",true)
		check(ui.muted and ui.level == "Expert","settings")
		ui.sync_settings("Recrue",false)
		ui._launch("Enquête")
		if ui.done: check(routes.pop_back() == "board","board")
		ui.audio.pressed.emit()
		check(ui.muted and routes.pop_back() == "sound","mute")
		shell.title_bar.get_node("WindowClose").pressed.emit()
		check(not ui.windows.has("Terminal"),"close")
		ui.shortcuts.get_node("Terminal").pressed.emit()
		check(ui.focused == "Terminal","reopen")
		var shortcut := InputEventKey.new()
		shortcut.keycode = KEY_M
		shortcut.alt_pressed = true
		shortcut.pressed = true
		root.push_input(shortcut,true)
		check(ui.focused == "Messagerie" and not ui.command.has_focus(),"Alt+M")
		for bounds in [Vector2(1920,1080),Vector2(1366,768),Vector2(1008,602)]:
			host.size = bounds
			for i in 4: await process_frame
			for w in ui.windows.values():
				check(Rect2(Vector2.ZERO,ui.desk.size).encloses(w.get_rect()),"off-screen "+str(w.name))
			check(ui.shortcuts.get_rect().end.y <= ui.desk.size.y,"shortcuts off screen")
			check(ui.tasks.get_parent().get_parent().get_parent().size.x <= bounds.x and ui.clock.get_global_rect().end.x <= bounds.x,"panel overflow")
		ui._toggle_menu()
		for i in 3: await process_frame
		check(ui.get_rect().encloses(ui.menu.get_rect()),"menu off screen")
		ui.queue_free()
		await process_frame
	print("GHOST_DESKTOP_TEST ", "OK" if failures.is_empty() else failures)
	quit(0 if failures.is_empty() else 1)
