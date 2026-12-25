"""For tests: serves the folder of archive.py like our release page would, big files in parts: spare_server.py <folder> [port]
Start the game with FACELAB_SPARE=http://127.0.0.1:8799 and all makers count as gone."""
import sys,os,json
from http.server import ThreadingHTTPServer,BaseHTTPRequestHandler
from urllib.parse import unquote
D=sys.argv[1]; PART=1900*1000*1000; F={}
for f in json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','module','FaceLabClone','generator','spare.json'),encoding='utf-8'))['files']:
    for i,p in enumerate(f.get('parts',[f['name']])): F[p]=(f['name'],i*PART,min(PART,f['size']-i*PART) if 'parts' in f else f['size'])
class H(BaseHTTPRequestHandler):
    def do_GET(s):
        n=unquote(s.path.lstrip('/'))
        if n not in F: s.send_error(404); return
        name,at,size=F[n]; r=s.headers.get('Range'); a=int(r.split('=')[1].split('-')[0]) if r else 0
        s.send_response(206 if r else 200); s.send_header('Content-Length',str(size-a)); r and s.send_header('Content-Range',f'bytes {a}-{size-1}/{size}'); s.end_headers()
        with open(os.path.join(D,name),'rb') as f:
            f.seek(at+a); left=size-a
            while left: b=f.read(min(1<<20,left)); s.wfile.write(b); left-=len(b)
    def log_message(s,*a): print(s.path,a[1],flush=True)
ThreadingHTTPServer(('127.0.0.1',int(sys.argv[2]) if len(sys.argv)>2 else 8799),H).serve_forever()
