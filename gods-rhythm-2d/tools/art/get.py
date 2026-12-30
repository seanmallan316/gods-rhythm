import json,subprocess,concurrent.futures as cf,sys
N="leafy_grass forrest_ground_01 grass_path_2 grass_path_3 aerial_grass_rock coast_sand_01 coast_sand_03 damp_beach_sand_02 stony_dirt_path brown_mud_leaves_01 forest_ground_04 rock_face_03 mossy_rock rocky_terrain_02 cliff_side castle_brick_01 castle_brick_07 medieval_blocks_05 snow_02 snow_field_aerial marble_rock_02 thatch_roof_angled reed_roof_03 mossy_stone_wall white_plaster_rough_01 worn_plaster_wall weathered_brown_planks wood_table_worn brown_planks_03 old_planks_02 forest_leaves_02 bark_brown_02 palm_tree_bark cobblestone_05 mossy_cobblestone roof_slates_02 rough_linen coral_ground_02 oak_wood_planks rock_wall_10".split()
def f(n):
    d=json.loads(subprocess.run(['curl','-sS','-m','30','-A','game-build','https://api.polyhaven.com/files/'+n],capture_output=True,text=True).stdout); o=[]
    for k,s in (('Diffuse','c'),('nor_gl','n'),('arm','a'),('Displacement','h')):
        if k in d: u=d[k]['1k']['jpg']['url']; subprocess.run(['curl','-sS','-m','60','-o',f'tex/{n}_{s}.jpg',u]); o.append(s)
    return n,o
with cf.ThreadPoolExecutor(10) as ex:
    for r in ex.map(f,N):
        if len(r[1])<4: print(r)
import cv2,numpy as np
R=[]
for n in N:
    a=cv2.resize(cv2.imread(f'tex/{n}_c.jpg'),(240,240),interpolation=3); cv2.putText(a,n[:26],(3,14),0,.42,(0,0,255),1); R.append(a)
cv2.imwrite('tex.jpg',np.vstack([np.hstack(R[i:i+8]) for i in range(0,40,8)]))
