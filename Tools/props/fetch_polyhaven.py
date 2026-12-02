"""Downloads Poly Haven (CC0) glTF model sets: python -I -X utf8 Tools/props/fetch_polyhaven.py <raw_dir> 1k <id> [id ...]. Put <raw_dir> in a new empty folder outside the repo; the files are data."""
import json,sys,os,urllib.request,hashlib
UA={'User-Agent':'asset-fetch/1.0'}
EXTRA={'exterior_aircon_unit':['02_diff']}
def get(u):
    return urllib.request.urlopen(urllib.request.Request(u,headers=UA),timeout=120).read()
root=sys.argv[1]; res=sys.argv[2]
for aid in sys.argv[3:]:
    files=json.loads(get(f'https://api.polyhaven.com/files/{aid}'))
    info=json.loads(get(f'https://api.polyhaven.com/info/{aid}'))
    g=files['gltf'][res]['gltf']
    d=os.path.join(root,aid); os.makedirs(d,exist_ok=True)
    json.dump({'info':{k:info.get(k) for k in ('name','authors','polycount','date_published','categories','tags')}},open(os.path.join(d,'_meta.json'),'w'),indent=1)
    def save(rel,url):
        p=os.path.join(d,rel); os.makedirs(os.path.dirname(p),exist_ok=True)
        if not os.path.exists(p): open(p,'wb').write(get(url))
    save(os.path.basename(g['url']),g['url'])
    for rel,v in g.get('include',{}).items(): save(rel,v['url'])
    # maps the glTF set leaves out but the game needs (finalize_glb.py builds the AC grille's RGBA from 02_diff + opacity)
    for m in EXTRA.get(aid,[]):
        f=files[m][res]['jpg']; save('textures/'+os.path.basename(f['url']),f['url'])
    print(aid,'ok',info.get('authors'),sum(os.path.getsize(os.path.join(a,f)) for a,_,fs in os.walk(d) for f in fs))
