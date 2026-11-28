# 30 — Engine Architecture (TWW decomp reference)

Source: zeldaret `tww` decompilation (`tww/` in scratchpad). All paths below are relative to that repo.
Purpose: technical reference for an ORIGINAL PC game. Describes *how the systems are organised*; no code is copied.
Tags: **CONFIRMED** = read directly in code; **INFERRED** = reasoned from code/naming, not proven; **UNKNOWN** = not determinable from the decomp (e.g. lives in game data or non-decompiled functions).

Game logic runs at a fixed 30 fps (one `fapGm_Execute` per frame; every speed below is "units per logic frame").

---

## 1. Layered code organisation

| Prefix / dir | Layer | Role | Evidence |
|---|---|---|---|
| `m_Do_*` (`src/m_Do`) | "machine/Do" platform layer | boot, heaps, GX graphics setup, pad read, DVD threads, memcard, audio glue, matrix stack (`mDoMtx_stack_c`), model helpers (`mDoExt_*`) | `src/m_Do/m_Do_main.cpp:404` |
| `f_ap_*` | app | wraps the framework per frame (`fapGm_Execute`) | `src/f_ap/f_ap_game.cpp:78` |
| `f_pc_*` | **process core** | generic process tree: create/execute/draw/delete queues, layers, priorities, profiles, REL loading | `src/f_pc/*` |
| `f_op_*` | **process "object" types** | typed processes: actor (`fopAc`), scene (`fopScn`), overlap/wipe (`fopOvlp`), camera (`fopCam`), environment/kankyo (`fopKy`), message (`fopMsg`), draw tags | `src/f_op/*` |
| `d_*` (`src/d`) | game ("dolzel") layer | stage/room loading, collision (`dBgS`, `dCcS`), camera, events, save, environment, menus, all actors (`src/d/actor/d_a_*.cpp`) | `src/d/*` |
| `c_*` / `SSystem/SComponent` | utility components | math (`cXyz`, `cSAngle` 16-bit angles), lists/trees, phases (`cPhs`), base collision (`cBgS`, `cCcS`), `cLib_addCalc` easing | `include/SSystem/SComponent/*` |
| `JSystem` (`libs/JSystem`) | Nintendo EAD middleware | J3D (models/anims), JKernel (heaps, archives, DVD/ARAM), JAudio, JParticle (JPA), JStudio (cutscene tracks), J2D (UI), JMessage, JUtility | `libs/JSystem/src/*` |
| `src/REL`, `src/c/c_dylink.cpp` | dynamic linking | most actors are RELs (relocatable modules) linked on demand by process name | `src/c/c_dylink.cpp:28,563` |

Angles everywhere are `s16` binary angles: 0x10000 = 360°, 0x4000 = 90°, 0x2000 = 45°, 0x100 ≈ 1.4°. (CONFIRMED, e.g. `cM_ssin`, `cLib_addCalcAngleS`.)

---

## 2. Main loop

`main()` creates a thread running `main01()` (`src/m_Do/m_Do_main.cpp:599`). `main01` (`:404`):

1. `mDoMch_Create()` – heaps, exception handler, RNG, DVD-error thread, memcard thread.
2. `mDoGph_Create()` – frame buffer/Z buffer/display lists.
3. `mDoCPd_Create()` – controllers.
4. `fapGm_Create()` – framework init + first scene request (`fpcNm_LOGO_SCENE_e`) (`src/f_ap/f_ap_game.cpp:84`).
5. `cDyl_InitAsync()` – start REL system; audio solid heap 0x166800 bytes (non-demo builds).
6. Infinite loop: `mDoCPd_Read()` → `mDoAud_Execute()` → `fapGm_Execute()` → debug.

`fapGm_Execute` → `fpcM_Management(NULL, fapGm_After)` then `cCt_Counter(0)` (frame counter).

`fpcM_Management` (`src/f_pc/f_pc_manager.cpp:267`) — the per-frame pipeline, in order:

```
MtxInit
checkDvdCondition()  -> if DVD error: skip the whole frame
cAPIGph_Painter()    -> render the PREVIOUS frame's draw lists (mDoGph_Painter)
fpcDt_Handler()      -> process pending deletions
fpcPi_Handler()      -> apply pending priority/layer changes
fpcCt_Handler()      -> advance pending creations (async phases)
fpcEx_Handler(fpcM_Execute)        -> execute every live process (16 "lines")
fpcDw_Handler(fpcM_DrawIterater, fpcM_Draw) -> every process's draw() = *enqueue* into draw lists
fapGm_After(): fopScnM_Management, fopOvlpM_Management, fopCamM_Management
```
(CONFIRMED.) Key design point: **draw() of game objects only registers packets into J3D draw buffers**; the GPU work for frame N is issued by `cAPIGph_Painter` at the start of frame N+1. This gives a one-frame pipeline between logic and rendering (INFERRED from order; consistent with `d_drawlist` buffers).

Draw buffers (`include/d/d_drawlist.h:665`): sky opa/xlu, P0/P1 (player), BG opa/xlu, main opa/xlu, filter, mask-off, invisible, 2D… (CONFIRMED list; exact sort keys UNKNOWN beyond J3DDrawBuffer defaults.)

---

## 3. Framework / process system (f_pc / f_op)

### 3.1 base_process_class (`include/f_pc/f_pc_base.h`)
Every object (scene, actor, camera, wipe, env, message) is a process with: type, unique `fpc_ProcID`, proc name (`s16` enum `fpcNm_*`), pause flag, init state, profile pointer, create request, **layer tag** (which scene layer it lives in), **line tag** (execute list 0–15), delete tag, priority, method table pointer, user param `mParameters` (u32), subtype. Size 0xB8.

### 3.2 Method tables
- `process_method_class` = {Create, Delete, Execute, IsDelete} (`include/f_pc/f_pc_method.h:10`).
- `leafdraw_method_class` adds Draw (`f_pc_leaf.h:11`).
- Actors chain: generic leaf methods → `g_fopAc_Method` (framework actor wrapper, `src/f_op/f_op_actor.cpp:309`) → actor's own `actor_method_class` (e.g. `l_daShip_Method`).

### 3.3 Profiles (static class descriptors)
`process_profile_definition` (`f_pc_profile.h:8`): layer ID, **list (line) ID**, list priority, proc name, sub-method, **instance size**, other size, parameters. Leaf profile adds draw priority; actor profile (`f_op_actor.h`, 0x30 bytes) adds actor methods, **initial status flags**, **group** (ACTOR/PLAYER/ENEMY/ENV/NPC) and **cull type**. Example `g_profile_SHIP` (`src/d/actor/d_a_ship.cpp` end): line 4, status SHOWMAP|CULL|…, cull = CULLBOX_CUSTOM. Profiles are looked up by name in `g_fpcPf_ProfileList_p`; REL code is linked asynchronously by `fpcLd_Load → cDyl_LinkASync(procName)` (`src/f_pc/f_pc_load.cpp:28`).

### 3.4 Create phases
Creation is **asynchronous, phase-based** (`cPhs_State`: INIT 0, LOADING 1, NEXT 2, STOP 3, COMPLEATE 4, ERROR 5 — `c_phase.h`). A create function returns INIT/LOADING while archives are still loading and is re-polled every frame by `fpcCt_Handler`; COMPLEATE inserts it into execute and draw queues. Typical actor create:
1. `fopAcM_ct` (construct), read params.
2. `dComIfG_resLoad(&phase, "ArcName")` → returns LOADING until the RARC is mounted.
3. `fopAcM_entrySolidHeap(this, createHeapCB, estimatedSize)` – build models inside a per-actor solid heap (§10).
4. init collision, return COMPLEATE.

### 3.5 Actor lifecycle (`src/f_op/f_op_actor.cpp`)
- **Create** (`fopAc_Create`, `:255`): first time: copy profile status/group/cull; read the spawn "append" (`fopAcM_prm_class`): params u32, position, angle, setID, room, scale bytes ×0.1, parent ID, argument; set `old = current = home`; `maxFallSpeed = -100`; default attention distance-table indices (misc 1, talk 2, battle 3, speak 7, carry 8, ship 15, door 16, treasure 16); init lighting (tevStr) for its room. Then call the actor's create; on COMPLEATE register to draw queue with profile priority.
- **Execute** (`:164`): skipped if menu/pause (unless NOPAUSE status), or event system says NOMOVE, or "stop status", or (NOCULLEXEC status && was culled last draw). Before execute: `old = current` (previous-frame snapshot used by collision). NaN/range asserts after.
- **Draw** (`:122`): skipped if stopped, NODRAW status, or (CULL status && `fopAcM_cullingCheck` says outside frustum). Also draws minimap icon.
- **IsDelete / Delete** (`:213`, `:228`): remove from actor & draw queues, free its solid heap, detach from demo (cutscene) actor slot, stop its sounds.

Actor base fields (`fopAc_ac_c`, f_op_actor.h): `home/old/current` (pos, angle, room), `shape_angle` (visual orientation vs. movement `current.angle`), `scale`, `speed` (vec), `speedF` (forward scalar), `gravity`, `maxFallSpeed`, `eyePos`, attention info, health, cull box/sphere + `cullSizeFar`, `model`, solid `heap`, `eventInfo`, `tevStr` (per-actor lighting).

### 3.6 Process tree / scenes
Scenes are processes with their **own layer**; actors are created into the "current" layer (`fpcLy_CURRENT_e`). Scene types seen: LOGO, TITLE, NAME (file select), OPEN, MENU, PLAY (`d_s_play.cpp`), ROOM (`d_s_room.cpp`, one per loaded room). Deleting a scene deletes its layer's children. Overlap processes (`fopOvlp`, `d_ovlp_fade*.cpp`) implement wipes between scenes. Camera (`fopCam`) and environment (`fopKy`: `KANKYO`, `KYEFF`, `KYEFF2`, `ENVSE` — `src/d/d_stage.cpp` `dKankyo_create`) are separate process kinds managed after execute/draw.

```mermaid
flowchart TD
  main01 --> fapGm_Execute --> fpcM_Management
  fpcM_Management --> Painter["cAPIGph_Painter (GPU: last frame)"]
  fpcM_Management --> Dt[fpcDt delete] --> Ct[fpcCt create phases] --> Ex[fpcEx execute 16 lines] --> Dw["fpcDw draw (enqueue packets)"]
  Dw --> After["fopScnM / fopOvlpM / fopCamM management"]
  subgraph Tree["process tree (layers)"]
    Root[root layer] --> PlayScene[PLAY scene layer]
    PlayScene --> RoomScene1[ROOM scene n]
    PlayScene --> Player[PLAYER actor]
    PlayScene --> Ship[SHIP actor]
    PlayScene --> Kankyo[KANKYO/KYEFF env procs]
    RoomScene1 -->|spawns from DZR| RoomActors[room actors]
    Root --> Camera[camera proc]
    Root --> Overlap[wipe/overlap proc]
  end
```
(Exact parent/child of each node: INFERRED from layer usage; mechanism CONFIRMED.)

### 3.7 Actor parameter system
- Placement entry gives a **32-bit `parameters`** word + position + angle(x,y,z s16) + `setID` (u16) (+ 3 scale bytes for SCOB/TGSC). Each actor decodes bitfields itself: `daObj::PrmAbstract(actor, width, shift)` = `(param >> shift) & ((1<<width)-1)` (`include/d/d_a_obj.h`). Angles x/z are often reused as extra parameter storage by individual actors (INFERRED, common in actor code).
- **Name table**: DZx entries name an actor by an 8-char string; `l_objectName[]` (`src/d/d_stage.cpp:437`) maps name → (proc name, `argument` subtype, GBA name). E.g. `"Ship"` → `fpcNm_SHIP_e`; `"Bms1"/"Bms2"` same proc with argument 0/1.
- **Persistence**: when spawning room actors the loader skips entries whose `setID` is flagged in save zone-actor bits (`dComIfGs_isActor(setID, roomNo)`, `src/d/d_stage.cpp:1693`) → killed/collected things stay gone.

---

## 4. File formats

### 4.1 RARC archive (`.arc`) — JKernel (`libs/JSystem/include/JSystem/JKernel/JKRArchive.h`)
Usually Yaz0-compressed on disc (JKRDecomp handles `Yaz0`; CONFIRMED in `JKRDvdRipper.cpp:280`).

| Struct | Offset | Field |
|---|---|---|
| SArcHeader | 0x00 | signature 'RARC' |
| | 0x04 | file_length |
| | 0x08 | header_length |
| | 0x0C | file_data_offset |
| | 0x10 | file_data_length |
| | 0x14–0x1F | unknown/reserved |
| SArcDataInfo | 0x00 | num_nodes (directories) |
| | 0x04 | node_offset |
| | 0x08 | num_file_entries |
| | 0x0C | file_entry_offset |
| | 0x10/0x14 | string table length / offset |
| | 0x18 | next_free_file_id (u16) |
| | 0x1A | sync_file_ids_and_indices (bool) |
| SDIDirEntry | | type (4cc), name_offset, name hash (u16), num_entries (u16), first_file_index |
| SDIFileEntry | | file_id u16, name_hash u16, flags(8)+name_offset(24), data_offset, data_size, runtime data ptr. flag 0x02 = directory |

Mount modes: MEM, ARAM (data kept in GameCube auxiliary RAM and streamed on demand), DVD. Island LOD models (`LODALL.arc`) are mounted to ARAM (`src/d/actor/d_a_lod_bg.cpp:221`).

Typical archives: `Stage.arc` (stage-wide: `stage.dzs`, `event_list.dat`, `vr_box` sky model, door stop models, demo `.stb`), `Room<N>.arc` (`room.dzr`, `room.dzb`, `model.bdl/model1..3.bdl`, `model*.btk`, `model*.brk`), per-actor object archives (e.g. `Ship`), `Always` (shared textures e.g. sea textures), `/res/Particle/Pscene%03d.jpc` particle scenes (`src/d/d_particle.cpp:795`), `Demo%02d` demo banks.

### 4.2 DZS / DZR stage & room data (`include/d/d_stage.h`, `src/d/d_stage.cpp`)
Same container for both:
```
fileHeader { int chunkCount; nodeHeader nodes[chunkCount]; }
nodeHeader { u32 tag (4cc); int entryNum; u32 offset (file-relative, fixed up to pointer at load) }
```
Decoding = for each handler in a table, find a chunk with that tag and call `handler(stage, node, entryNum, file)` (`dStage_dt_c_decode`, `src/d/d_stage.cpp`).

Chunk handlers (CONFIRMED tag lists from `dStage_dt_c_stageLoader` / `roomLoader` / `roomReLoader` / `layerLoader`):

| Tag | In | Meaning (handler) | Entry layout (CONFIRMED where a struct exists) |
|---|---|---|---|
| STAG | dzs | stage info | near f32, far f32, cameraMapToolID u8, prop u8 (bit0 key disp; bits1-7 save table), particle/upButton u16, stageType (bits16-18 of u32: OUTDOORS, DUNGEON, MISC, BOSS, SUBDUNGEON, FF1, MINIBOSS, SEA) + timeH + schedule, schbit/cull far |
| MEMA | dzs | memory map: per-block heap sizes | u32 size each → `createMemoryBlock(i, size+0x300)` |
| MECO | dzs | room → memory block | {u8 roomNo, u8 blockID} |
| MULT | dzs | multi-room placement (sea) | {f32 transX, f32 transZ, s16 angle, u8 roomNo, u8 waveMax} |
| PLYR | both | player spawn points | actor entry |
| CAMR / RCAM | both | camera definitions | {char camType[16]; u8 arrowIdx; 3×u8} |
| AROB / RARO | both | camera "arrows" (pos+angle) | {cXyz pos; csXyz angle; s16} |
| ACTR / TGOB | both | actors | `stage_actor_data_class`: name[8], params u32, pos cXyz, angle csXyz, setID u16 (0x20 bytes) |
| SCOB / TGSC / DOOR | both | scaled actors / doors | as above + scale u8[3] (0x24 incl. padding — padding INFERRED) |
| TRES | both | treasure chests | name[8] + prmBase |
| ACT0–9,a,b / SCO0–b / TRE0–b | dzr | **layered** actors per story layer | chosen by `dComIfG_play_c::getLayerNo(room)` |
| RTBL | both | room-load table | entries {u8 num, u8 reverb(&0x7F), u8 timePass(&3), u8* rooms}; each room byte: bits0-5 room no, bit7 "has BG" |
| 2DMA/2Dma | both | minimap info | 0x38-byte struct; byte 0x36 = ocean XZ |
| Pale | both | palette (colour sets) | actor C0/K0, BG0–3 C0/K0, fog colour, virt idx, fog start/end Z |
| Colo | both | palette selector | palette_id[8], change_rate |
| Virt | both | sky box colours | cloud, sky, horizon ("UsoUmi"), haze colours |
| EnvR | both | env selector | pselect_id[8] |
| LGHT / LGTV | both | point lights / light vector | pos, radius, colour, fluctuation |
| SCLS | both | scene exits | {stage[8], start u8, room u8, wipe u8} |
| PPNT/PATH, RPPN/RPAT | both | stage / room paths | path → point list |
| SOND | both | positional ambient sound | name[8], pos, params |
| EVNT | both | event triggers | name[15] + flags, spawn switch |
| FILI | dzr | room file info | `mParam` bitfield: dark on (bit0), AGB flags, DarkNo (bits3-6), PhotoDepth (7-14), **GlobalWindLevel (bits18-19)**, PathWindEffect (bit20), ParticleNo (21-28), SongOk (bit30); `f32 seaLevel` |
| FLOR | both | dungeon floors | f32 + floorNo |
| SHIP | dzr | ship spawn | {cXyz pos; s16 angle; u8; u8} |
| LBNK | dzr | per-layer demo bank no. → `Demo%02d.arc` | u8[] |
| TGDR | both | door triggers | tgsc entries |
| DMAP | dzs | dungeon map transform | originX, originZ, scale, offsetY |

### 4.3 DZB collision mesh (`room.dzb`) — `cBgD_t` (`include/SSystem/SComponent/c_bg_w.h:87`)
Header: vtx count/ptr (Vec), tri count/ptr, block count/ptr, octree node count/ptr, group count/ptr, tri-info count/ptr, flag.
- `cBgD_Tri_t` (0x0A): vtx0, vtx1, vtx2 (u16), info id (u16), group (u16).
- `cBgD_Tree_t` (0x14): flag, parent, 8 children (branch) or block index (leaf) → **octree** for spatial queries.
- `cBgD_Grp_t` (0x34): name, scale/rot/trans, parent/sibling/child, **room id**, first vtx, tree idx, info (group info: low 8 bits room-read index, bits 11+ sound id).
- `cBgD_Ti_t` (0x10, "poly info"): 4 u32 bitfields. Decoded by `dBgS` (`src/d/d_bg_s.cpp`):
  - info0: cam ID (0-7), material sound (8-12), exit ID (13-18), poly colour (19-26)
  - info1: link no (0-7), wall code (8-11), special code (12-15), **attribute** (16-20 → NORMAL, DIRT, WOOD, STONE, GRASS, GIANT_FLOWER, LAVA, VOID, DAMAGE, CARPET, SAND, ICE, METAL, WATER, FREEZE, ELECTRICITY, WATERFALL…), ground code (21-25)
  - info2: CamMoveBG (bits 0-7), RoomCamId (8-15), RoomPathId (16-23), RoomPathPntNo (24-31) (`d_bg_s.cpp:251-272`)

### 4.4 J3D model & animation files (`libs/JSystem/src/J3DGraphLoader`)
All are "J3D" block files: header magic `J3D1`/`J3D2` + type (`bmd3`, `bdl4`, `bmt3`, `bls1`…), then 4cc blocks.

| File | Magic/type | Blocks (CONFIRMED tags in loader) | Notes |
|---|---|---|---|
| .bmd | J3D2 bmd3 | INF1 (scene graph), VTX1 (vertex arrays), EVP1 (envelopes/skin weights), DRW1 (draw matrices), JNT1 (joints), SHP1 (shapes), MAT3 (materials), TEX1 (textures) | model |
| .bdl | J3D2 bdl4 | same + MDL3 (precompiled GX display lists) | faster to draw; used for rooms (`model.bdl`) |
| .bmt | bmt3 | MAT3/MAT2 + TEX1 | material swap |
| .bck | ANK1 | key-framed joint transform anim | `J3DAnmTransformKeyData`: attribute(loop mode), decShift (rotation scale), frameMax, table/scale/rot/trans counts+offsets |
| .bca | ANF1 | full-frame joint anim | |
| .btk | TTK1 | texture SRT key anim (scrolling water, etc.) | per material/texmtx tables |
| .brk | TRK1 | TEV register (colour) key anim | C-reg and K-reg tables |
| .bpk/.bpa | PAK1/PAF1 | material colour | |
| .btp | TPT1 | texture pattern (flipbook) | |
| .bla/.blk | CLF1/CLK1 | cluster (blend shape) | |
| .bva | VAF1 | visibility | |
| .bvk? | VCK1/VCF1 | vertex colour | extension name INFERRED |

### 4.5 Event data (`event_list.dat`, `include/d/d_event_data.h`)
Header with offsets/counts for: Event, Staff, Cut, Data, FData (floats), IData (ints), SData (strings). Event (0xB0): name[32], priority, up to 20 staff indices, start/finish flag checks. Staff: name, type, first cut. Cut: name, start flags (3), first data, next cut. Data: name, type (FLOAT/VEC/INT/STRING) + index/size into typed pools. Actors query their staff ID (`dComIfGp_evmng_getMyStaffId("Ship", this, 0)`) and current cut name (ship parses the first 2 chars as a number, `d_a_ship.cpp:3504`).

### 4.6 Cutscene tracks (JStudio)
`dDemo_manager_c` (`src/d/d_demo.cpp:618`) creates a `JStudio::TControl` with adaptors for JStage (actors/camera/lights), JAudio, JParticle and JMessage, then parses a binary demo (`.stb`; extension INFERRED, parser `JStudio::TParse`). Actors take part via `dDemo_actor_c` slots (`demoActorID` on every actor); if present the ship enters `procToolDemo`.

---

## 5. Stage / room system

### 5.1 Hierarchy
**Stage** (e.g. `sea`, a dungeon) = `Stage.arc` + `stage.dzs`; contains up to **64 rooms** (`dStage_roomControl_c::mStatus[64]`, `src/d/d_stage.cpp:2423`). Each room = `Room<N>.arc` with `room.dzr` (data), `room.dzb` (collision), `model*.bdl` + `.btk/.brk` (visuals; loaded by the BG actor `d_a_bg.cpp:134-155`).

### 5.2 Room streaming (CONFIRMED, `src/d/d_stage.cpp:182-290, 2263`)
1. Player ground check returns a polygon → its BG group's **room-read index** (`GetGrpRoomInfId`).
2. `RTBL[index]` lists the rooms that must be resident while standing there (+ time-pass and reverb).
3. `loadRoom(n, rooms)`:
   - if any room is currently loading (flag 0x02) or deleting (0x04): do nothing this frame;
   - mark every loaded room (0x01) **not** in the list as deleting (0x04) and return — **unload first**;
   - otherwise create **one** missing room scene per call (`fopScnM_CreateReq(ROOM_SCENE, param=roomNo)`), flag 0x02 (or 0x0A if no BG).
4. Room scene phases (`src/d/d_s_room.cpp:150-290`): (0) register proc id → (1) async-mount `Room%d` into its preallocated memory block → (2) parse `room.dzr`, layered demo bank, particle scene → (3) wait demo arc + particle data, then spawn actors → (4) wait for player, set map image, story-flag fixups.
5. Each room gets a **fixed-size JKRExpHeap "memory block"** inside the archive heap, sized by MEMA (+0x300) and assigned by MECO → no fragmentation from streaming (`createMemoryBlock`, `:354`). Up to 16 blocks.
6. **Zones**: each loaded room owns a save "zone" (`dSv_zone_c`, 32 max) for temporary switches/actor flags; `zoneCountCheck` keeps a zone alive for 2 room transitions before clearing it (`:262`).
7. Display gating: `checkRoomDisp` = flag 0x10 set and 0x08 clear.

### 5.3 The ocean grid (CONFIRMED)
- Sea stage is a **7×7 grid of 100 000-unit sectors** centred on the origin (−350 000…+350 000). Grid coord = `floor(pos/100000 + 0.5)` clamped −3..3 (`src/d/d_map.cpp:1753`).
- Sector room number = `(gx+3) + (gz+3)*7 + 1` → rooms 1–49 (`src/d/d_com_inf_game.cpp:1384`; `d_map.cpp:200` uses the 0-based form).
- Wave amplitude per sector comes from MULT `waveMax` (default 10) into a 9×9 table with a 1-sector border (`daSea_WaterHeightInfo_Mng`, `src/d/actor/d_a_sea.cpp:122`).
- A finer 14×14 grid of 50 000-unit quadrants (4 per sector) selects SCLS "mesh scene" entries (`dComIfGd_getMeshSceneList`, `d_com_inf_game.cpp:1249`) — used to compute the return place from the last ship position (purpose INFERRED).
- **Island LOD**: `d_a_lod_bg` mounts `/res/Stage/sea/LODALL.arc` into ARAM when the player is within `scale.x*20000` (from placement), loads `/lodNN/bdl/model.bdl` into a solid heap, and draws it while distance < `scale.x*20000 + 20000`, fading alpha 16/frame and hiding it once the real room is loaded; beyond 150 000 units the LOD model is **sunk below the horizon** by `(dist−150000)*0.1` (`d_a_lod_bg.cpp:40, 213-300`). Clipper far plane raised to 500 000 for it (`:348`).

---

## 6. Collision

### 6.1 Background collision — dBgS
- `dBgS` holds up to 256 registered BG worlds (`dBgW`; static room meshes from DZB, plus `dBgS_MoveBgActor` moving platforms with per-frame matrices; heightfield `dBgW_HF`; deformable `dBgW_deform`).
- Queries: ground (`GndChk`), line (`LinChk`, incl. camera-specific `dBgS_CamLinChk`), roof, sphere, water (`WtrChk`), spline group (`SplGrpChk`). Octree per mesh.
- **Actor collision helper `dBgS_Acch`** (`src/d/d_bg_s_acch.cpp`): given pos/old pos/speed and N **wall circles** (`dBgS_AcchCir::SetWall(heightOffset, radius)`), `CrrPos()` does ground snap, wall push-out per circle, roof check and water check; exposes `ChkGroundHit`, `ChkWallHit`, `ChkWaterHit`, `GetGroundH`, per-circle wall angle. Ship uses 3 circles r=250 at heights 0/75/150 plus a 4th re-set every frame to absolute y −600 (`d_a_ship.cpp:4601-4604`).
- Polygon attributes drive footsteps/material sounds, exits, camera IDs, room-read IDs and path vectors (current flow: ship samples `dPath_GetPolyRoomPathVec` to drift with water currents, `d_a_ship.cpp:3793`).

### 6.2 Hit collision — dCcS (`include/SSystem/SComponent/c_cc_s.h`)
Three channels per object: **At** (attack, max 256), **Tg** (target/hurtbox, max 768), **Co** (body push, max 256); 1280 objects total; spatial divide area. Shapes: sphere, cylinder, capsule (cps), triangle (`dCcD_Sph/Cyl/Cps/Tri`). Each actor has a `dCcD_Stts` with a **weight** (0–255) used to split push-back; ship weight 0xF0 (`d_a_ship.cpp:4618`). At/Tg have type masks (e.g. ship's Tg ignores WATER/LIGHT types). Results are collected in `cCcS::Move` each frame; actors poll `ChkTgHit` etc. next frame.

---

## 7. Event / cutscene system
- `dEvt_info_c` per actor: command (TALK, DEMO, DOOR, GETITEM, CATCH), condition bits (can-talk, can-door, …). Actors raise conditions each frame (`eventInfo.onCondition(dEvtCnd_CANTALK_e)`) and request events (`fopAcM_orderSpeakEvent`).
- `dEvent_manager_c` runs `event_list.dat` events: staffs = named participants; each frame actors read their current cut and act. `dComIfGp_event_moveApproval(actor)` → FORCE / NOMOVE / normal, gating execute/draw of non-participants (`f_op_actor.cpp:126,178`). During events the cull far distance can be scaled (`dComIfGp_event_getCullRate`).
- JStudio demos (§4.6) drive actors/camera/particles/sound from authored tracks.

---

## 8. Save data (`include/d/d_save.h`, `include/m_Do/m_Do_MemCardRWmng.h`)
| Block | Offset | Size | Content |
|---|---|---|---|
| dSv_player_c | 0x000 | 0x380 | status A (max life/life in quarter hearts, rupees, equip, X/Y/Z items, wallet, magic), status B (time/date etc.), **return place** (stage[8], room, point), items[21], got-item flags, item counts/max, bag items (spoils/bait/delivery), collectibles, map (fog-of-war bits per island), info (name), config, `statusC` recollection copies |
| dSv_memory_c[16] | 0x380 | 0x24 each | per save-stage-table: chest bits, 4×32 switch bits, item bits, visited rooms, key count, dungeon items (map/compass/boss key/boss beaten/heart container/boss demo) |
| dSv_ocean_c | 0x5C0 | 0x64 | u16[50] per-sector data (meaning INFERRED: salvage/treasure flags per sea room) |
| dSv_event_c | 0x624 | 0x100 | 2048 global event bits |
| dSv_reserve_c | 0x724 | 0x50 | reserved |
| total dSv_save_c | | 0x778 (packed 0x768 on card) | |

Runtime-only (`dSv_info_c`, 0x12A0): current-stage memory copy, dungeon bits, **32 zones** (room temp switches + actor-alive bits), restart point (pos, angle, room, last speedF/mode), temp event bits, **turn restart** (incl. ship position/angle and "has ship"). Card file: 0x2000 bytes = save count, version, **3 slots × 0x770** (packed data + u64 checksum), u32 checksum; written to two mirrored copies (`m_Do_MemCardRWmng.cpp:35-59`).

Save-stage table (`dSv_save_c::SaveStageTbl`): SEA, SEA2, FF, DRC, FW, TOTG, ET, WT, GT, HYRULE, SHIP, MISC, SUBDUNGEON, SUBDUNGEON_NEW, BLUE_CHU_JELLY, TEST.

---

## 9. JSystem summary (`libs/JSystem/src`)
| Lib | Use in TWW |
|---|---|
| JKernel | `JKRExpHeap` (general), `JKRSolidHeap` (bump allocator, per actor), ARAM heap, RARC archives (MEM/ARAM/DVD), Yaz0 decompression, DVD rippers, threads |
| J3DGraphBase/Animator/Loader | models (`J3DModelData` shared, `J3DModel` instance), materials/TEV, joint callbacks (ship rotates helm/sail/mast joints in callbacks, `d_a_ship.cpp:110`), anim players (`mDoExt_bckAnm`, `btkAnm`, `brkAnm`), draw buffers |
| JParticle | JPA emitters; scene particle packs `Pscene%03d.jpc` per room (`d_particle.cpp:795`) |
| JStudio | cutscene timeline (`TControl`, `TParse`, adaptors) |
| JAudio | sequenced music + SE; JAZelAudio game glue (`src/JAZelAudio`) |
| J2DGraph / JMessage | 2D UI (BLO screens), text/message system |
| JUtility | console, gamepad (`JUTGamePad`), reports, fonts |
| JFramework | `JFWSystem` init (sys heap, FIFO, ARAM sizes) |

---

## 10. Memory & performance techniques
- **Fixed heap budget** (USA/PAL, `src/m_Do/m_Do_machine.cpp:532-595`): game heap 0x2CE800 (≈2.8 MB) for actors, archive heap 0xA51400 (≈10.3 MB) for resources, command heap 4 KB, "Zelda" heap = rest of system arena − 64 KB, audio solid heap 0x166800, ARAM: 10 MB audio + ≈5.8 MB graphics.
- **Per-actor solid heaps** (`fopAcM_entrySolidHeap`, `src/f_op/f_op_actor_mng.cpp:311`): models are built in a bump allocator carved from the game heap. With an estimated size it tries that first; with size 0 it builds into a max-size heap, measures used bytes, then **re-creates a heap of exactly that size** and rebuilds (`:350-395`). Deleting an actor frees one block → minimal fragmentation.
- **Room memory blocks** pre-sized per stage (MEMA/MECO) → streaming never fragments.
- **ARAM-backed archives** for big, rarely-used data (island LODs).
- **REL modules**: actor code loaded only when an actor of that profile is created (`cDyl_LinkASync`).
- **Frustum culling per actor** (`fopAcM_cullingCheck`, `:590`): 14 preset AABBs + 8 preset spheres (e.g. box 0 = ±40×125 high; box 8 = ±600×900; spheres r 50–400), or custom; optional `cullSizeFar` scales the far plane per actor; events can scale it globally. Actors flagged NOCULLEXEC skip *logic* too when culled.
- **Event gating**: actors not in an event are frozen (NOMOVE) — cheap cutscenes.
- **Ocean**: only a 65×65 vertex window (800-unit cells, 51 200 units square) around the player is simulated and drawn, edges faded over 6 cells (§ sailing doc).
- **Wave/sea, collision, octree**, one-room-per-frame streaming, one-frame-delayed GPU submission.
- Debug: heap check tables and per-frame fill checks (`m_Do_main.cpp:42-170`).

---

## 11. Takeaways for an original PC engine
1. Keep the **process model**: uniform create(async phases)/execute/draw/delete with profiles (class descriptors carrying size, update list, draw priority, cull shape). Easy to hot-load/stream.
2. Separate `old` vs `current` transform per object, snapshot before update — collision and interpolation both need it.
3. **Two-tier world**: stage → rooms; rooms resident sets come from a table keyed by the floor polygon you stand on (designer-authored, no distance heuristics). Unload before load; one room per frame.
4. **Open sea** = coarse grid of sectors (100 000 units ≈ 1 km if 1 unit = 1 cm — scale INFERRED) with per-sector wave strength and distant LOD proxies that sink below the horizon.
5. Data chunks as `{tag,count,offset}` tables → trivially versioned level format; story "layers" swap actor sets without separate levels.
6. Persistent per-placement IDs (`setID`) + per-room temporary zones for respawn rules.
