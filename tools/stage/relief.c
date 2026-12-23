// Light and shade of a carved surface, from a height picture (metres, larger = nearer to the viewer). gcc -O3 -march=native -ffast-math -shared -fPIC
#include <math.h>
#include <stdlib.h>
static inline float at(const float*h,int w,int H,float x,float y){ int i=(int)x,j=(int)y; if(i<0)i=0; if(j<0)j=0; if(i>w-2)i=w-2; if(j>H-2)j=H-2; float u=x-i,v=y-j; if(u<0)u=0;if(u>1)u=1;if(v<0)v=0;if(v>1)v=1; const float*p=h+(long)j*w+i; return (p[0]*(1-u)+p[1]*u)*(1-v)+(p[w]*(1-u)+p[w+1]*u)*v; }
// how much of the sky in front each point sees. ppm: pixels per metre, reach in metres
void ao(const float*h,int w,int H,float ppm,float reach,int dirs,float*out){
  int steps=14; float r0=1.2f, k=powf(reach*ppm/r0,1.f/(steps-1));
  for(int y=0;y<H;y++)for(int x=0;x<w;x++){ float c=h[(long)y*w+x],s=0; unsigned rn=(x*73856093u)^(y*19349663u); float jit=((rn>>7)&1023)/1023.f;
    for(int d=0;d<dirs;d++){ float a=(d+jit)*6.2831853f/dirs,ca=cosf(a),sa=sinf(a),m=0,r=r0*(.8f+.4f*jit); for(int i=0;i<steps;i++,r*=k){ float px=x+ca*r,py=y+sa*r; if(px<0||py<0||px>=w-1||py>=H-1)break; float t=(at(h,w,H,px,py)-c)/(r/ppm); if(t>m)m=t; } float si=m/sqrtf(1+m*m); s+=1-si*si; }
    out[(long)y*w+x]=s/dirs; } }
// light of a small lamp at (lx,ly) pixels, lz metres in front, with the shadows the carving throws on itself. nx,ny,nz: the surface. soft: size of the flame
void lamp(const float*h,const float*n,int w,int H,float ppm,float lx,float ly,float lz,float soft,float*out){
  for(int y=0;y<H;y++)for(int x=0;x<w;x++){ long q=(long)y*w+x; float c=h[q],dx=(lx-x)/ppm,dy=(ly-y)/ppm,dz=lz-c,d2=dx*dx+dy*dy+dz*dz,d=sqrtf(d2); const float*N=n+q*3; float nl=(N[0]*dx+N[1]*dy+N[2]*dz)/d; if(nl<=0){out[q]=0;continue;}
    // walk towards the lamp over the height picture
    float fl=sqrtf(dx*dx+dy*dy)*ppm,ux=(lx-x)/(fl+1e-6f),uy=(ly-y)/(fl+1e-6f),sl=dz/(fl/ppm+1e-6f),vis=1; unsigned rn=(x*2654435761u)^(y*40503u); float r=1.f+((rn>>9)&255)/255.f*.6f;
    for(int i=0;i<90&&r<fl&&r<420;i++){ float px=x+ux*r,py=y+uy*r; if(px<0||py<0||px>=w-1||py>=H-1)break; float ray=c+sl*r/ppm+.0002f,hh=at(h,w,H,px,py),o=(ray-hh)/(r/ppm*soft/(d+1e-4f)+.0003f); if(o<vis){vis=o;if(vis<=0){vis=0;break;}} r*=1.075f; r+=.35f; }
    out[q]=nl*vis*vis*(3-2*vis)/(d2+.02f); } }
