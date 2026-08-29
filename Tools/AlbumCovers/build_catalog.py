"""Author the local cover catalog. No network/API calls; source atlases are user supplied."""
import json
from pathlib import Path
ROOT = Path(__file__).resolve().parents[2]
assets=[]
def add(id,category,rect,tags='',sheet='UndergroundAtlas',cutout=None,weight=1):
    x,y,w,h=rect
    assets.append(dict(id=id,category=category,resource='AlbumCovers/'+sheet,x=x,y=y,width=w,height=h,
        tags=tags.split(),cutout=category not in ('background','texture') if cutout is None else cutout,weight=weight))
# Source coordinates exclude captions, borders, and neighboring sprites.
for id,x,tags in [('night_city',24,'boom_bap underground city_night'),('alley',150,'boom_bap dark'),('subway',272,'old_school boom_bap underground'),('rooftop',398,'emo lonely'),('basement',520,'old_school dark'),('empty_road',643,'emo lonely slow'),('powerlines',765,'emo city_night')]:
    add(id,'background',(x,44,107,193),tags)
for id,x,tags in [('static_room',24,'dark'),('desktop_noise',112,'hyperpop fast'),('black_void',287,'minimal lonely'),('paper_wall',462,'old_school'),('purple_abstract',727,'hyperpop cute')]:
    add(id,'background',(x,546,71,71),tags,cutout=False)
subjects=[('human_silhouette',930,49,90,90,'boom_bap underground'),('hooded_person',1035,49,87,90,'dark underground'),('back_view',1135,49,86,90,'emo lonely'),('hair_silhouette',1240,50,80,87,'hyperpop'),('hands_on_head',1340,50,86,89,'emo'),('skull',1433,50,73,88,'dark aggressive'),('hood_mask',932,154,88,89,'dark'),('bucket_mask',1034,155,88,88,'boom_bap'),('purple_rapper',1142,155,85,89,'hyperpop'),('angel',1290,156,110,88,'emo lonely'),('black_cat',1431,153,70,94,'cute'),('crow',935,254,80,85,'dark'),('microphone_hand',1038,255,75,84,'vocal boom_bap'),('balaclava',1133,255,96,84,'aggressive'),('prayer_hands',1255,254,112,90,'emo')]
for id,x,y,w,h,tags in subjects:add(id,'subject',(x,y,w,h),tags)
objects=[('crt',33,302,84,73,'hyperpop'),('boombox',139,303,101,69,'old_school boom_bap'),('cassette',270,305,80,62,'boom_bap old_school'),('cd',385,301,72,72,'hyperpop'),('headphones',488,298,85,77,'boom_bap'),('cigarette',582,298,75,74,'emo'),('cup',702,303,47,71,'emo'),('street_light',797,297,55,80,'city_night'),('chain_fence',30,396,99,89,'underground'),('dumpster',152,400,105,86,'underground'),('hydrant',291,403,56,82,'boom_bap'),('telephone',385,400,66,88,'old_school'),('medicine',485,403,73,77,'emo'),('spray_can',598,407,46,78,'underground'),('lighter',703,404,52,78,'dark'),('trash_bag',794,402,66,83,'dark')]
for id,x,y,w,h,tags in objects:add(id,'object',(x,y,w,h),tags)
for id,rect,tags in [('banana',(543,278,68,69),'cute'),('toilet',(624,278,64,78),'hyperpop'),('microwave',(710,278,101,68),'hyperpop'),('old_computer',(823,274,112,81),'old_school'),('traffic_cone',(541,358,67,83),'underground'),('plastic_chair',(710,359,66,81),'lonely'),('pizza',(865,367,65,74),'cute'),('fish',(932,369,87,65),'hyperpop')]:
    add(id,'object',rect,tags,'InternetAtlas')
syms=[('star',937,392,56,54,'cute'),('heart',1018,392,64,60,'emo cute'),('cross',1119,392,39,57,'emo'),('fire',1191,391,55,59,'aggressive high'),('broken_heart',1265,392,67,57,'emo lonely'),('eye',1346,391,66,63,'hyperpop'),('smiley',1441,392,65,62,'hyperpop'),('barcode',933,462,79,55,'old_school'),('advisory',1031,462,80,54,'boom_bap'),('warning',1127,462,63,54,'aggressive'),('cursor',1220,461,54,58,'hyperpop'),('love',1277,472,74,38,'emo'),('sad_face',1365,461,62,56,'lonely'),('target',1445,460,61,59,'aggressive')]
for id,x,y,w,h,tags in syms:add(id,'symbol',(x,y,w,h),tags)
add('rose','symbol',(302,356,78,105),'emo','InternetAtlas')
add('blue_fire','symbol',(302,272,58,80),'hyperpop','InternetAtlas')
# Generic animals, objects and old-web fragments only: no Pepe, Doge, celebrity faces or logos.
memes=[('cat_white',(9,39,70,82)),('cat_shout',(94,38,78,83)),('cat_blue',(181,43,70,82)),('cat_black',(341,34,83,90)),('cat_tuxedo',(441,36,78,88)),('hamster',(265,129,75,95)),('pigeon',(347,131,75,95)),('alien',(539,131,76,94)),('mannequin',(621,131,73,92)),('t_pose',(705,132,74,92)),('404',(1052,44,98,68)),('wtf',(1170,44,92,66)),('lol',(1284,45,93,66)),('bruh',(1413,46,101,60)),('no_signal',(1058,126,116,47)),('loading',(1187,126,148,48)),('error',(1358,124,103,54)),('giant_cursor',(1062,184,79,82)),('hourglass',(1465,120,49,57)),('sad_file',(1385,190,57,68)),('system_popup',(376,568,136,132)),('warning_popup',(551,568,146,108)),('loading_popup',(711,793,222,91)),('trash_cat',(384,733,117,149))]
for id,rect in memes:add('meme_'+id,'meme',rect,'hyperpop weird','InternetAtlas',cutout=True)
for i,(id,x) in enumerate([('grain',24),('rgb_lines',112),('scanlines',200),('dust',287),('cracks',374),('paper',462),('photocopy',550),('mesh',638),('purple_dust',726),('blocks',814)]):
    add('texture_'+id,'texture',(x,546,71,71),'old_school' if i%2==0 else 'hyperpop',cutout=False)
for id,rect,tags in [('checker',(919,566,54,62),'hyperpop'),('grid',(983,566,59,62),'hyperpop'),('wire',(1052,566,65,62),'hyperpop'),('spiral',(1127,566,59,62),'emo'),('globe',(1198,566,65,62),'old_school'),('waveform',(1274,566,69,62),'boom_bap'),('flames',(1355,566,68,62),'aggressive'),('window_frame',(1435,566,73,62),'hyperpop')]:
    add('graphic_'+id,'graphic',rect,tags,cutout=True)
def place(x,y,w,h,j=.025):return dict(x=x,y=y,width=w,height=h,jitter=j)
comps=[]
for id,w,c,s,o,sy,g,t in [
('CENTER_SUBJECT',4,-3,(.23,.21,.56,.73),(.04,.61,.28,.30),(.71,.1,.18,.2),(.05,.05,.9,.9),(.07,.07,.84,.15)),
('BOTTOM_SUBJECT',3,-1,(.26,.39,.5,.65),(.7,.62,.26,.28),(.1,.18,.19,.2),(.05,.05,.9,.9),(.08,.08,.8,.15)),
('LEFT_SUBJECT',4,-3,(.03,.24,.58,.77),(.64,.58,.3,.32),(.69,.16,.18,.2),(.55,.17,.4,.5),(.51,.08,.45,.17)),
('FULL_BACKGROUND',1,.1,(.40,.58,.24,.36),(.12,.65,.23,.25),(.76,.13,.14,.16),(.04,.04,.92,.92),(.08,.12,.84,.14)),
('PORTRAIT_CLOSEUP',1,1,(.10,.12,.82,.96),(.69,.65,.3,.35),(.08,.33,.2,.23),(.02,.02,.96,.96),(.06,.07,.86,.15)),
('OBJECT_COLLAGE',.1,5,(.23,.29,.49,.60),(.32,.32,.42,.45),(.68,.15,.28,.3),(.05,.06,.9,.88),(.05,.08,.88,.19)),
('MINIMAL_CENTER',4,-3.9,(.33,.36,.34,.45),(.72,.73,.13,.15),(.43,.17,.13,.14),(.1,.1,.8,.8),(.12,.08,.76,.13)),
('DESKTOP_MESS',.02,6,(.31,.27,.59,.67),(.25,.25,.43,.44),(.07,.16,.29,.32),(.02,.02,.96,.96),(.1,.09,.84,.2))]:
    comps.append(dict(id=id,weight=w,chaosWeight=c,subject=place(*s),objects=place(*o,.07),symbols=place(*sy,.07),graphic=place(*g,0),text=place(*t,0)))
bands=[]
for lo,mc,omin,omax,smin,smax,emin,emax,j,r,d,to,st,fx in [
(0,0,0,2,0,2,0,0,.01,2,0,.06,.10,['noise','color_tint']),
(25,0,1,2,0,2,0,0,.035,8,.03,.09,.20,['noise','color_tint','posterize']),
(40,.05,1,3,1,2,1,2,.05,12,.06,.12,.30,['noise','scanline','jpeg']),
(50,.15,2,3,1,3,1,3,.07,18,.10,.14,.40,['noise','rgb_shift','jpeg']),
(60,.30,2,4,1,3,2,4,.10,26,.14,.17,.52,['noise','rgb_shift','glitch','jpeg']),
(70,.50,2,4,2,3,3,6,.13,35,.21,.20,.65,['noise','rgb_shift','glitch','jpeg','high_contrast']),
(80,.75,3,4,2,4,3,6,.16,48,.28,.22,.78,['crt','rgb_shift','glitch','jpeg','posterize']),
(90,1,3,5,2,4,5,10,.23,70,.38,.24,.95,['pixelate','crt','rgb_shift','glitch','jpeg','posterize'])]:
    bands.append(dict(min=lo,memeChance=mc,objectMin=omin,objectMax=omax,symbolMin=smin,symbolMax=smax,extraMin=emin,extraMax=emax,jitter=j,rotation=r,distortion=d,textureOpacity=to,effectStrength=st,effects=fx))
rules=[]
for dim,tag,words in [('genre','boom_bap','boom bap|boom_bap|boombap|地下'),('genre','old_school','old school|old_school|oldschool|经典|复古'),('genre','emo','emo|lonely|孤独|失恋'),('genre','hyperpop','hyperpop|glitch|internet|网络|电脑'),('mood','lonely','lonely|alone|empty|孤独|一个人|夜晚'),('mood','aggressive','rage|fight|angry|愤怒|战斗|街头'),('theme','underground','underground|basement|still alive|地下|活着|活下去'),('theme','love','heart|love|breakup|爱|分手|心碎'),('visual','computer','computer|404|error|电脑|错误'),('visual','city_night','city|night|街|夜|城市')]:
    rules.append(dict(dimension=dim,tag=tag,keywords=words.split('|')))
font={
'A':'01110/10001/10001/11111/10001/10001/10001','B':'11110/10001/10001/11110/10001/10001/11110','C':'01111/10000/10000/10000/10000/10000/01111','D':'11110/10001/10001/10001/10001/10001/11110','E':'11111/10000/10000/11110/10000/10000/11111','F':'11111/10000/10000/11110/10000/10000/10000','G':'01111/10000/10000/10111/10001/10001/01111','H':'10001/10001/10001/11111/10001/10001/10001','I':'11111/00100/00100/00100/00100/00100/11111','J':'00111/00010/00010/00010/10010/10010/01100','K':'10001/10010/10100/11000/10100/10010/10001','L':'10000/10000/10000/10000/10000/10000/11111','M':'10001/11011/10101/10101/10001/10001/10001','N':'10001/11001/10101/10011/10001/10001/10001','O':'01110/10001/10001/10001/10001/10001/01110','P':'11110/10001/10001/11110/10000/10000/10000','Q':'01110/10001/10001/10001/10101/10010/01101','R':'11110/10001/10001/11110/10100/10010/10001','S':'01111/10000/10000/01110/00001/00001/11110','T':'11111/00100/00100/00100/00100/00100/00100','U':'10001/10001/10001/10001/10001/10001/01110','V':'10001/10001/10001/10001/10001/01010/00100','W':'10001/10001/10001/10101/10101/10101/01010','X':'10001/10001/01010/00100/01010/10001/10001','Y':'10001/10001/01010/00100/00100/00100/00100','Z':'11111/00001/00010/00100/01000/10000/11111',
'0':'01110/10001/10011/10101/11001/10001/01110','1':'00100/01100/00100/00100/00100/00100/01110','2':'01110/10001/00001/00010/00100/01000/11111','3':'11110/00001/00001/01110/00001/00001/11110','4':'00010/00110/01010/10010/11111/00010/00010','5':'11111/10000/10000/11110/00001/00001/11110','6':'01110/10000/10000/11110/10001/10001/01110','7':'11111/00001/00010/00100/01000/01000/01000','8':'01110/10001/10001/01110/10001/10001/01110','9':'01110/10001/10001/01111/00001/00001/01110',
'_':'00000/00000/00000/00000/00000/00000/11111','.':'00000/00000/00000/00000/00000/00110/00110',':':'00000/00110/00110/00000/00110/00110/00000','-':'00000/00000/00000/11111/00000/00000/00000','/':'00001/00010/00010/00100/01000/01000/10000','?':'01110/10001/00001/00010/00100/00000/00100',' ':'00000/00000/00000/00000/00000/00000/00000'}
cat=dict(version='underground-atlas-v1',size=512,tagBoost=2.5,inheritanceChance=.8,assets=assets,tagRules=rules,compositions=comps,chaosBands=bands,
    palettes=[dict(id=id,dark=d,light=l,accent=a,weight=1,tags=t.split()) for id,d,l,a,t in [('purple','#120A25','#ECD9FC','#B86CFF','hyperpop city_night'),('cold','#081E2D','#DEEBF3','#6AA9B3','emo lonely'),('green','#0C160B','#DBE8BA','#A7E82D','underground old_school'),('rose','#250B25','#F8D9EB','#ED669C','love cute'),('silver','#0E1013','#EBEBE2','#A8A6BB','boom_bap old_school')]],
    metadata=['REC','CAM 01','NO SIGNAL','03:27 AM','200X','PLAYLIST_01','UNDERGO','LOCAL / OFFLINE'],brokenTitles=['FINAL_FINAL_2','UNTITLED_07.WAV','ERROR_404','NO_SIGNAL','???','LOADING_99'],glyphs=[dict(character=k,rows=v) for k,v in font.items()])
cat['effectRules']=[dict(tag='boom_bap',chance=.3,strength=.72,effects=['grayscale']),dict(tag='old_school',chance=.6,strength=.8,effects=['duotone','high_contrast']),dict(tag='emo',chance=.5,strength=.28,effects=['blur','duotone']),dict(tag='hyperpop',chance=.35,strength=.4,effects=['invert','rgb_shift'])]
p=ROOT/'Assets/Resources/AlbumCovers/catalog.json';p.write_text(json.dumps(cat,ensure_ascii=False,indent=2)+'\n')
print({category:sum(a['category']==category for a in assets) for category in sorted({a['category'] for a in assets})})
