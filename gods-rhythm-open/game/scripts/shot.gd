extends Node
## For testing: -- --shot=name.png --at=x,z --look=yaw,pitch,dist --hour=9 --frames=40 --storm=1
var o := {}
func _ready() -> void: for a in OS.get_cmdline_user_args(): var q := a.trim_prefix("--").split("=", true, 1); o[q[0]] = q[1] if q.size() > 1 else "1"
func has(k: String) -> bool: return o.has(k)
func nums(k: String) -> Array: return Array(str(o[k]).split(",")).map(func(v): return float(v))
func snap(f: String) -> void: await RenderingServer.frame_post_draw; var im := get_viewport().get_texture().get_image(); im.convert(Image.FORMAT_RGBA8); im.linear_to_srgb(); im.save_png(f)
