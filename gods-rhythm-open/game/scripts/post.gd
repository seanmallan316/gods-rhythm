class_name Post extends CompositorEffect
## Runs the end of the picture on the graphics card: copy, glow, beams, then the finished frame.
var rd: RenderingDevice; var sh: RID; var smp: RID; var ubo: RID; var pipes := {}; var T := {}; var F := {}; var size := Vector2i.ZERO; var nz: RID; var u := PackedFloat32Array(); var lock := Mutex.new(); var sets := {}; var ok := false; var made := []
const N_ := 144
func _init() -> void:
	effect_callback_type = EFFECT_CALLBACK_TYPE_POST_TRANSPARENT; access_resolved_color = true; access_resolved_depth = true; u.resize(N_)
	RenderingServer.call_on_render_thread(start.bind((load("res://shaders/post.glsl") as RDShaderFile).get_spirv(), (load("res://tex/noise.png") as Texture2D).get_rid()))
func start(sp: RDShaderSPIRV, noise: RID) -> void:
	rd = RenderingServer.get_rendering_device(); if not rd: return
	sh = rd.shader_create_from_spirv(sp); var s := RDSamplerState.new(); s.min_filter = RenderingDevice.SAMPLER_FILTER_LINEAR; s.mag_filter = RenderingDevice.SAMPLER_FILTER_LINEAR; s.mip_filter = RenderingDevice.SAMPLER_FILTER_LINEAR; s.max_lod = 8.0; smp = rd.sampler_create(s)
	s.repeat_u = RenderingDevice.SAMPLER_REPEAT_MODE_REPEAT; s.repeat_v = RenderingDevice.SAMPLER_REPEAT_MODE_REPEAT; T["rep"] = rd.sampler_create(s); nz = RenderingServer.texture_get_rd_texture(noise); ubo = rd.uniform_buffer_create(N_ * 4); ok = sh.is_valid()
func _notification(w: int) -> void:
	if w == NOTIFICATION_PREDELETE and rd: RenderingServer.call_on_render_thread(wipe.bind(rd, made))
static func wipe(d: RenderingDevice, L: Array) -> void: for r in L: if d.texture_is_valid(r): d.free_rid(r)
func tex(w: int, h: int, mips := 1) -> RID:
	var f := RDTextureFormat.new(); f.format = RenderingDevice.DATA_FORMAT_R16G16B16A16_SFLOAT; f.width = maxi(w, 1); f.height = maxi(h, 1); f.mipmaps = mips; f.usage_bits = RenderingDevice.TEXTURE_USAGE_SAMPLING_BIT | RenderingDevice.TEXTURE_USAGE_COLOR_ATTACHMENT_BIT; var t := rd.texture_create(f, RDTextureView.new()); made.append(t); return t
func sized(s: Vector2i) -> void:
	wipe(rd, made)
	made.clear(); size = s; T.copy = tex(s.x, s.y); T.glow = tex(s.x >> 2, s.y >> 2, 5); T.ray = tex(s.x >> 2, s.y >> 2); F.copy = fb(T.copy); F.ray = fb(T.ray); T.g = []; F.g = []
	for i in 5: var q := rd.texture_create_shared_from_slice(RDTextureView.new(), T.glow, 0, i); T.g.append(q); F.g.append(fb(q))
func fb(t: RID) -> RID: return rd.framebuffer_create([t])
func feed(v: PackedFloat32Array) -> void: u = v
func pipe(f: RID) -> RID:
	var k := rd.framebuffer_get_format(f)
	if not pipes.has(k): var bl := RDPipelineColorBlendState.new(); bl.attachments = [RDPipelineColorBlendStateAttachment.new()]; pipes[k] = rd.render_pipeline_create(sh, k, RenderingDevice.INVALID_FORMAT_ID, RenderingDevice.RENDER_PRIMITIVE_TRIANGLES, RDPipelineRasterizationState.new(), RDPipelineMultisampleState.new(), RDPipelineDepthStencilState.new(), bl)
	return pipes[k]
func pass_to(to: RID, L: Array, m: Vector3) -> void:
	var us: Array[RDUniform] = []
	for i in 5: var q := RDUniform.new(); q.uniform_type = RenderingDevice.UNIFORM_TYPE_SAMPLER_WITH_TEXTURE; q.binding = i; q.add_id(T.rep if i == 3 else smp); q.add_id(L[i]); us.append(q)
	var b := ubos[int(m.x)] if m.x != 2.0 else ubos[5 + nth]; var w := u.duplicate(); w[40] = m.x; w[41] = m.y; w[42] = m.z; rd.buffer_update(b, 0, N_ * 4, w.to_byte_array()); var qb := RDUniform.new(); qb.uniform_type = RenderingDevice.UNIFORM_TYPE_UNIFORM_BUFFER; qb.binding = 5; qb.add_id(b); us.append(qb)
	var st := UniformSetCacheRD.get_cache(sh, 0, us); var dl := rd.draw_list_begin(to); rd.draw_list_bind_render_pipeline(dl, pipe(to)); rd.draw_list_bind_uniform_set(dl, st, 0); rd.draw_list_draw(dl, false, 1, 3); rd.draw_list_end()
var ubos: Array[RID] = []; var nth := 0
func _render_callback(_t: int, d: RenderData) -> void:
	if not ok: return
	if ubos.is_empty(): for i in 12: ubos.append(rd.uniform_buffer_create(N_ * 4))
	var b: RenderSceneBuffersRD = d.get_render_scene_buffers(); var s := b.get_internal_size(); if s.x < 8 or s.y < 8: return
	if s != size: sized(s)
	var c := b.get_color_layer(0); var z := b.get_depth_layer(0); u[0] = s.x; u[1] = s.y; u[15] = float(s.x) / s.y; var N: RID = nz
	pass_to(F.copy, [c, z, N, N, N], Vector3(0, 0, 0)); pass_to(F.g[0], [T.copy, z, N, N, N], Vector3(1, 2.0 / s.x, 2.0 / s.y))
	for i in range(1, 5): nth = i; pass_to(F.g[i], [T.g[i - 1], z, N, N, N], Vector3(2, .75 / maxi(s.x >> (1 + i), 1), .75 / maxi(s.y >> (1 + i), 1)))
	if u[14] > .01 or u[55] > .01: pass_to(F.ray, [T.copy, z, N, N, N], Vector3(3, 0, 0))
	var out := FramebufferCacheRD.get_cache_multipass([c], [], 1); pass_to(out, [T.copy, z, T.glow, N, T.ray], Vector3(4, 0, 0))
