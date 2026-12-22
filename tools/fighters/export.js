// node export.js : reads /tmp/rb/web (characters and motions from github.com/microsoft/Microsoft-Rocketbox), writes the game's files
const p=require('/tmp/3d/node_modules/puppeteer-core'),fs=require('fs');const OUT=process.env.OUT||'/tmp/rb/out';fs.mkdirSync(OUT,{recursive:true});
(async()=>{const b=await p.launch({executablePath:'/usr/bin/google-chrome',headless:'new',args:['--no-sandbox','--use-angle=swiftshader','--enable-unsafe-swiftshader']});const g=await b.newPage();g.on('pageerror',e=>console.log('E',e.message));await g.goto('http://localhost:8123/tools/fighters/export.html');await g.waitForFunction('window.ready',{timeout:60000,polling:200});
const jobs=JSON.parse(fs.readFileSync(__dirname+'/cast.json'));const only=process.argv[2]||'';
if(only!='moves')for(const f of jobs.fighters){if(only&&only!=f.id)continue;const r=await g.evaluate((u,d,c)=>fighter(u,d,c),`/rbw/${f.from}/${f.from}_facial.fbx`,f.drop||[],f.cut||null);fs.writeFileSync(`${OUT}/ft_${f.id}.bytes`,Buffer.from(r.data,'base64'));delete r.data;console.log(f.id,JSON.stringify(r));}
if(!only||only=='moves'){const parts=[];for(const m of jobs.moves){const r=await g.evaluate((u,n,a,b)=>move(u,n,20,a,b),`/rbw/anim/${m[1]}.fbx`,m[0],m[2]||0,m[3]||1e9);parts.push(Buffer.from(r.data,'base64'));delete r.data;if(parts.length==1)console.log(r.names.join(' '));delete r.names;console.log(m[0],JSON.stringify(r));}
 fs.writeFileSync(`${OUT}/ft_moves.bytes`,Buffer.concat([Buffer.from([4]),Buffer.from('RWM1'),Buffer.from([parts.length]),...parts]));}
await b.close();})();
