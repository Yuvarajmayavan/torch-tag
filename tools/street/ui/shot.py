# draws an html page into a picture with a clear background:  python3 shot.py page.html out.png w h
import sys,os,json,subprocess,glob
from playwright.sync_api import sync_playwright
p,o,w,h=sys.argv[1],sys.argv[2],int(sys.argv[3]),int(sys.argv[4])
with sync_playwright() as pw:
    b=pw.chromium.launch(executable_path=os.environ.get('CHROME') or None); g=b.new_page(viewport=dict(width=w,height=h)); g.goto('file://'+os.path.abspath(p)); g.wait_for_timeout(300); g.screenshot(path=o,omit_background=True); b.close()
