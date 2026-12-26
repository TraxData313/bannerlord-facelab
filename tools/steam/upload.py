"""Uploads the release zip to the Steam Workshop with the uploader that comes with the game. Steam must be open and signed in.

    python tools/steam/upload.py create                          a new item, private (only once: the number goes into item.txt)
    python tools/steam/upload.py update --notes "v0.1.1 - ..."   a new version of that item
        --page          also sends description.bbcode and thumbnail.jpg, over anything edited on the Steam page
        --visibility    Private, FriendsOnly or Public. Left out: stays as it is
        --dry           only writes and shows the task file

It uploads what is inside dist/FaceLab-<version>.zip, never the folder in Modules: that one holds finished heads.
The uploader ends with a crash about "Cannot read keys", that is normal. Only the words "Uploading done!" count.
The title of the item is the Name in SubModule.xml."""
import argparse, os, re, shutil, subprocess, sys, zipfile
from xml.sax.saxutils import quoteattr

HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.dirname(os.path.dirname(HERE)); ITEM = os.path.join(HERE, 'item.txt')
TAGS = ['Graphical Enhancement', 'Utility', 'Native', 'Singleplayer', 'v1.5.7']

p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
p.add_argument('what', choices=['create', 'update']); p.add_argument('--notes', default=''); p.add_argument('--page', action='store_true')
p.add_argument('--visibility', choices=['Private', 'FriendsOnly', 'Public']); p.add_argument('--dry', action='store_true'); a = p.parse_args()
new = a.what == 'create'; item = open(ITEM).read().strip() if os.path.exists(ITEM) else ''
if new and item: sys.exit('The item exists already: ' + item)
if not new and not (item.isdigit() and a.notes): sys.exit('update needs the number in item.txt and --notes')

version = re.search(r'<Version value="(v[\d.]+)"', open(os.path.join(ROOT, 'module', 'FaceLabClone', 'SubModule.xml'), encoding='utf-8').read()).group(1)
work = os.path.join(ROOT, 'dist', 'steam'); shutil.rmtree(work, ignore_errors=True); os.makedirs(work)
with zipfile.ZipFile(os.path.join(ROOT, 'dist', f'FaceLab-{version}.zip')) as z:
    if any(n.endswith('.tpac') for n in z.namelist()): sys.exit('There are finished heads in the zip')
    z.extractall(work)
v = lambda name, value: f'        <{name} Value={quoteattr(value, {chr(10): "&#10;"})}/>\n'
x = v('ModuleFolder', os.path.join(work, 'FaceLabClone'))
if a.notes: x += v('ChangeNotes', a.notes)
if new or a.page:
    text = open(os.path.join(HERE, 'description.bbcode'), encoding='utf-8').read().strip()
    if len(text.encode()) > 7900: sys.exit('Steam takes 8000 bytes, the description is longer')
    x += v('ItemDescription', text) + v('Image', os.path.join(HERE, 'thumbnail.jpg'))
x += '        <Tags>\n' + ''.join(f'            <Tag Value="{t}"/>\n' for t in TAGS) + '        </Tags>\n'
if new or a.visibility: x += v('Visibility', 'Private' if new else a.visibility)
head = '    <CreateItem/>\n' if new else f'    <GetItem>\n        <ItemId Value="{item}"/>\n    </GetItem>\n'
task = os.path.join(work, 'task.xml'); open(task, 'w', encoding='utf-8').write(f'<Tasks>\n{head}    <UpdateItem>\n{x}    </UpdateItem>\n</Tasks>\n')      # <Tasks> must be the first thing in the file
print(open(task, encoding='utf-8').read())
if a.dry: sys.exit()

game = subprocess.run(['powershell', '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', os.path.join(ROOT, 'tools', 'game_folder.ps1')], capture_output=True, text=True).stdout.strip()
r = subprocess.run([os.path.join(game, 'bin', 'Win64_Shipping_Client', 'TaleWorlds.MountAndBlade.SteamWorkshop.exe'), task], cwd=work, stdin=subprocess.DEVNULL, capture_output=True, text=True, errors='replace')
out = r.stdout + r.stderr; last = ''
for l in out.splitlines():
    if l != last: print(l)
    last = l
m = re.search(r'Item ID is\D*(\d+)', out)
if new and m: open(ITEM, 'w').write(m.group(1) + '\n'); print('item', m.group(1))
sys.exit(0 if 'Uploading done!' in out else 'The uploader did not say "Uploading done!". Look at the items on Steam before you try again, a new one may be there already')
