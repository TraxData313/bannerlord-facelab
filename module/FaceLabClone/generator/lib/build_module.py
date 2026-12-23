"""Race, monster and registration XML of a head module (reads the game's skins.xml / monsters.xml, writes only the staged module)."""
import copy,os,xml.etree.ElementTree as ET
from common import NATIVE_DATA as N
def write(M,mod,title,races,dll=None,skins=None):
    """races: race id -> {vanilla head mesh: new head mesh}"""
    D=os.path.join(M,'ModuleData'); os.makedirs(D,exist_ok=True); sk=ET.parse(os.path.join(N,'skins.xml')).getroot(); human=[x for x in sk if x.get('id')=='human'][0]; o=ET.Element('skins')
    for R,mp in races.items():
        race=copy.deepcopy(human); race.set('id',R)
        for s in race.findall('skin'):
            if s.get('mesh_maturity_type')=='adult' and s.get('face_meta_mesh') in mp: s.set('face_meta_mesh',mp[s.get('face_meta_mesh')]); print(R,s.get('name'),s.get('face_meta_mesh')); n=0
            else: continue
            for b in s.iter('eyebrow_mesh'):
                if b.get('name') in mp: b.set('name',mp[b.get('name')]); n+=1
            print('  own eyebrow meshes',n)
            if skins and R in skins:
                f=s.find('face_textures')
                for x in list(f)[1:]: f.remove(x)
                for i,(a,l) in enumerate(skins[R]): ET.SubElement(f,'face_texture',{'name':a,'lod_material':l,'color':'0xFFFFFFFF','tags':'face_texture%d'%(i+5)})
        o.append(race)
    ET.indent(o,'\t'); ET.ElementTree(o).write(os.path.join(D,'skins.xml'),encoding='utf-8',xml_declaration=True)
    mons={m.get('id'):m for m in ET.parse(os.path.join(N,'monsters.xml')).getroot().iter('Monster')}; o=ET.Element('Monsters')
    def chain(i):
        m=mons[i]; b=m.get('base_monster'); c=[m]
        while b and b!='human': m=mons[b]; c.append(m); b=m.get('base_monster')
        return c[::-1]
    for R in races:
        ET.SubElement(o,'Monster',{'id':R,'base_monster':'human'})
        for suf in ('_child','_settlement','_settlement_slow','_settlement_fast'):
            a={}; kids=[]
            for m in chain('human'+suf): a.update(m.attrib); kids=[copy.deepcopy(k) for k in m] or kids
            a['id']=R+suf; a['base_monster']='human'; ET.SubElement(o,'Monster',a).extend(kids)
    ET.indent(o,'\t'); ET.ElementTree(o).write(os.path.join(D,'monsters.xml'),encoding='utf-8',xml_declaration=True); print('monsters',len(o))
    open(os.path.join(D,'project.mbproj'),'w',encoding='utf-8').write(PROJ); sub='' if not dll else SUB.format(dll=dll); dep=['Native','SandBoxCore','Sandbox','CustomBattle']+(['FaceLab'] if dll else [])
    open(os.path.join(M,'SubModule.xml'),'w',encoding='utf-8').write(XML.format(title=title,mod=mod,dep='\n'.join(f'    <DependedModule Id="{d}" />' for d in dep),sub=sub))
PROJ='''<?xml version="1.0" encoding="utf-8"?>
<base xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xmlns:xsd="http://www.w3.org/2001/XMLSchema" type="solution">
  <file id="soln_skins" name="ModuleData/skins.xml" type="skin" />
  <file id="soln_monsters" name="ModuleData/monsters.xml" type="monster" />
</base>
'''
SUB='''    <SubModule>
      <Name value="{dll}" />
      <DLLName value="{dll}.dll" />
      <SubModuleClassType value="{dll}.SubModule" />
      <Tags />
    </SubModule>
'''
XML='''<?xml version="1.0" encoding="utf-8"?>
<Module>
  <Name value="{title}" />
  <Id value="{mod}" />
  <Version value="v0.1.0" />
  <DefaultModule value="false" />
  <ModuleCategory value="Singleplayer" />
  <ModuleType value="Community" />
  <DependedModules>
{dep}
  </DependedModules>
  <SubModules>
{sub}  </SubModules>
  <Xmls>
    <XmlNode>
      <XmlName id="Monsters" path="monsters" />
    </XmlNode>
  </Xmls>
</Module>
'''
