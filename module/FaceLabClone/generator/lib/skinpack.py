"""textures and materials for a head package: PNG arrays -> package items, copying the vanilla head material with other maps"""
from common import *; import tempfile,json
from build_heads import G
MT=bytes.fromhex('9313b01d0269194f83bab37a39830717')
def texture(name,img,fmt,usage):
    """item in the form a working installed mod uses: one pixel entry holding every mip"""
    from PIL import Image
    d=tempfile.mkdtemp(dir=W); p=os.path.join(d,name+'.png'); Image.fromarray(img).save(p,compress_level=1); out,_,_=tpac.write_texture(p,name,fmt,usage,mips=True,inline=True,out_dir=d,force=True,tex_flags=[]); r=parse_table(open(out,'rb').read()[0x24:]); b=open(out,'rb').read()
    e=[e for e in r['ents'] if e['type']==tpac.TEX_PIXELS][0]; s=b[e['off']:e['off']+e['st']]; pix=bytes(tpac.lz4_decompress(s,e['raw'])) if e['st']<e['raw'] else s; c=s if e['st']<e['raw'] else pix
    import shutil; shutil.rmtree(d); g=G(name+'/tex'); return g,(g,name,0,r['type'],r['rec'],[(pix,c,g,tpac.TEX_PIXELS,0,1)])
def material(name,src,tex):
    """vanilla material `src` with slots replaced; tex: slot -> texture guid"""
    r=native(src,HX(MT)); m,_=tpac.parse_mtl(r['rec']+bytes(16),0); m['tex']=[(s,tex.get(s,g)) for s,g in m['tex']]; rec=tpac.pack_mtl(m); L=struct.unpack_from('<Q',rec,0)[0]; g=G(name+'/mtl'); return (g,name,0,MT,rec[:8+L],[])
def shine(name,sex):
    """the game's own shine map of the head as a texture of ours, for slot 4 of both materials: the game doesn't load a borrowed one, and the skin has no shine then"""
    return texture(name+'_skin_s',game_picture(f'head_{sex}_a_s'),'bc1','specularmap')
