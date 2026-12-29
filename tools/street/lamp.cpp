// The light of the street, worked out once here so that the phone only has to look it up.
//   g++ -O3 -march=native -ffast-math -o lamp lamp.cpp -lembree4 -lpthread
//   lamp cull <scene.bin> <views.bin> <out.bin>            which faces can be seen from anywhere a player can stand
//   lamp bake <scene.bin> <size> <rays> <out folder>       light map (sqrt coded), direction map, light at single points
#include <embree4/rtcore.h>
#include <atomic>
#include <cmath>
#include <cstdint>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <algorithm>
#include <thread>
#include <vector>
#include <string>
using namespace std;
struct V{float x,y,z;};
static inline V operator+(V a,V b){return{a.x+b.x,a.y+b.y,a.z+b.z};} static inline V operator-(V a,V b){return{a.x-b.x,a.y-b.y,a.z-b.z};} static inline V operator*(V a,float k){return{a.x*k,a.y*k,a.z*k};} static inline V operator*(V a,V b){return{a.x*b.x,a.y*b.y,a.z*b.z};}
static inline float dot(V a,V b){return a.x*b.x+a.y*b.y+a.z*b.z;} static inline V cross(V a,V b){return{a.y*b.z-a.z*b.y,a.z*b.x-a.x*b.z,a.x*b.y-a.y*b.x};} static inline float len(V a){return sqrtf(dot(a,a));} static inline V norm(V a){float l=len(a);return l>1e-12f?a*(1/l):V{0,1,0};} static inline float lum(V a){return .3f*a.x+.59f*a.y+.11f*a.z;}
struct Tri{V a,b,c,alb,em;float solid;};
struct Lamp{float t;V p,c,aim;float size,cosO,cosI;};
struct Face{V O,A,B,N0,Na,Nb;int32_t x,y,w,h,n;float q[16];};       // place = O + i*A + j*B at dot (i,j); q = the edge in dots
struct Pnt{V p,n;};
static vector<Tri> T;static vector<Lamp> Lm;static vector<Face> F;static vector<Pnt> P;static vector<V> Sky;static int SW,SH;static RTCScene S;
static void rd(FILE*f,void*p,size_t n){if(n&&fread(p,1,n,f)!=n){fprintf(stderr,"short file\n");exit(1);}}
static void load(const char*n){FILE*f=fopen(n,"rb");int32_t h[6];rd(f,h,24);T.resize(h[0]);Lm.resize(h[1]);F.resize(h[2]);P.resize(h[3]);SW=h[4];SH=h[5];rd(f,T.data(),T.size()*sizeof(Tri));rd(f,Lm.data(),Lm.size()*sizeof(Lamp));rd(f,F.data(),F.size()*sizeof(Face));rd(f,P.data(),P.size()*sizeof(Pnt));Sky.resize(SW*SH);rd(f,Sky.data(),Sky.size()*12);fclose(f);}
static vector<int> Id;
static void build(){RTCDevice d=rtcNewDevice(nullptr);S=rtcNewScene(d);rtcSetSceneBuildQuality(S,RTC_BUILD_QUALITY_HIGH);RTCGeometry g=rtcNewGeometry(d,RTC_GEOMETRY_TYPE_TRIANGLE);for(size_t i=0;i<T.size();i++)if(T[i].solid>.5f)Id.push_back((int)i);float*v=(float*)rtcSetNewGeometryBuffer(g,RTC_BUFFER_TYPE_VERTEX,0,RTC_FORMAT_FLOAT3,12,Id.size()*3);unsigned*x=(unsigned*)rtcSetNewGeometryBuffer(g,RTC_BUFFER_TYPE_INDEX,0,RTC_FORMAT_UINT3,12,Id.size());for(size_t i=0;i<Id.size();i++){memcpy(v+i*9,&T[Id[i]].a,36);x[i*3]=i*3;x[i*3+1]=i*3+1;x[i*3+2]=i*3+2;}rtcCommitGeometry(g);rtcAttachGeometry(S,g);rtcCommitScene(S);}
static inline bool shut(V o,V d,float far){RTCRay r;r.org_x=o.x;r.org_y=o.y;r.org_z=o.z;r.dir_x=d.x;r.dir_y=d.y;r.dir_z=d.z;r.tnear=1e-3f;r.tfar=far;r.time=0;r.mask=-1;r.flags=0;rtcOccluded1(S,&r);return r.tfar<0;}
static inline int hit(V o,V d,float&t){RTCRayHit r;r.ray.org_x=o.x;r.ray.org_y=o.y;r.ray.org_z=o.z;r.ray.dir_x=d.x;r.ray.dir_y=d.y;r.ray.dir_z=d.z;r.ray.tnear=1e-3f;r.ray.tfar=1e9f;r.ray.time=0;r.ray.mask=-1;r.ray.flags=0;r.hit.geomID=RTC_INVALID_GEOMETRY_ID;r.hit.primID=RTC_INVALID_GEOMETRY_ID;r.hit.instID[0]=RTC_INVALID_GEOMETRY_ID;rtcIntersect1(S,&r);if(r.hit.geomID==RTC_INVALID_GEOMETRY_ID)return -1;t=r.ray.tfar;return Id[r.hit.primID];}
struct Rng{uint64_t s;explicit Rng(uint64_t k):s(k*0x9E3779B97F4A7C15ull+0x632BE59BD9B4E019ull){next();next();}inline uint32_t next(){s=s*6364136223846793005ull+1442695040888963407ull;uint32_t x=(uint32_t)(((s>>18)^s)>>27),r=(uint32_t)(s>>59);return(x>>r)|(x<<((32-r)&31));}inline float f(){return(next()>>8)*(1.f/16777216.f);}};
static inline V sky(V d){if(d.y<0)return{.012f,.010f,.016f};float u=atan2f(d.x,d.z)*(.5f/(float)M_PI);u-=floorf(u);float v=asinf(min(1.f,d.y))*(2/(float)M_PI);int x=min(SW-1,(int)(u*SW)),y=min(SH-1,(int)((1-v)*SH));return Sky[y*SW+x];}
static inline void basis(V n,V&t,V&b){float s=copysignf(1.f,n.z),a=-1/(s+n.z),c=n.x*n.y*a;t={1+s*n.x*n.x*a,s*c,-s*n.x};b={c,s+n.y*n.y*a,-n.y};}
static vector<V> AU,AV,AN;       // the sides of the flat lamps
static inline float face(const Lamp&l,V w){       // how much of a spot goes this way (w: from the lamp)
    if(l.t<.5f||l.t>1.5f)return 1;float c=dot(l.aim,w);if(c<=l.cosO)return 0;float k=min(1.f,(c-l.cosO)/max(1e-4f,l.cosI-l.cosO));return k*k*(3-2*k);}
static inline float guess(const Lamp&l,int i,V p,V n){if(l.t>2.5f)return lum(l.c)*max(0.f,dot(n,l.aim*-1)+l.size*.5f);V d=l.p-p;float q=dot(d,d)+l.size*l.size*.1f+1e-4f,r=1/sqrtf(q);float c=dot(d,n)*r+l.size*r*.6f;if(c<=0)return 0;c=min(c,1.f);float k=lum(l.c)*c/q;if(l.t>1.5f){float e=-dot(AN[i],d)*r+l.size*r*.5f;if(e<=0)return 0;return k*4*min(1.f,e);}return k*(face(l,d*(-r))+(l.t>.5f?.0002f:0));}
struct Cell{vector<int> id;vector<float> k;};static vector<Cell> G;static float GX=-31,GY=-1,GZ=-26,GS=1.25f;static int NX=58,NY=14,NZ=46;static void area(){if(const char*e=getenv("LAMPGRID")){float x1,z1;sscanf(e,"%f,%f,%f,%f",&GX,&GZ,&x1,&z1);NX=(int)((x1-GX)/GS)+1;NZ=(int)((z1-GZ)/GS)+1;}}
static inline const Cell&cell(V p){int x=min(NX-1,max(0,(int)((p.x-GX)/GS))),y=min(NY-1,max(0,(int)((p.y-GY)/GS))),z=min(NZ-1,max(0,(int)((p.z-GZ)/GS)));return G[(y*NZ+z)*NX+x];}
static void lists(){G.resize(NX*NY*NZ);atomic<int> it(0);auto f=[&]{int c;while((c=it++)<(int)G.size()){int x=c%NX,z=(c/NX)%NZ,y=c/NX/NZ;Rng r(c+77);V lo={GX+x*GS,GY+y*GS,GZ+z*GS};vector<pair<float,int>> a;for(size_t i=0;i<Lm.size();i++){if(Lm[i].t>2.5f){a.push_back({1e9f,(int)i});continue;}V q=Lm[i].p;auto ax=[](float v,float l,float h){return v<l?l-v:v>h?v-h:0;};V d={ax(q.x,lo.x,lo.x+GS),ax(q.y,lo.y,lo.y+GS),ax(q.z,lo.z,lo.z+GS)};float e=lum(Lm[i].c)*(Lm[i].t>1.5f?4:1)/(dot(d,d)+.05f);if(e>.0016f)a.push_back({e,(int)i});}sort(a.rbegin(),a.rend());if(a.size()>90)a.resize(90);for(auto&q:a){int ok=0;for(int s=0;s<14;s++){V p=lo+V{r.f(),r.f(),r.f()}*GS;if(Lm[q.second].t>2.5f){ok+=!shut(p,Lm[q.second].aim*-1,400);continue;}V d=Lm[q.second].p+V{r.f()-.5f,r.f()-.5f,r.f()-.5f}*(Lm[q.second].size*.8f)-p;float l=len(d);ok+=!shut(p,d*(1/l),l-.03f);}G[c].id.push_back(q.second);G[c].k.push_back(.06f+.94f*ok/14.f);}}};thread a(f),b(f);a.join();b.join();}
// light straight from one lamp, picked by chance; gives the light it throws on (p,n) and the way to it
static inline V lamp(V p,V n,Rng&r,float xi,V&w,const vector<int>&id,const float*cdf,int m,float sum){
    if(sum<=0)return{0,0,0};float q=xi*sum;int i=(int)(upper_bound(cdf,cdf+m,q)-cdf);if(i>=m)i=m-1;float pr=(cdf[i]-(i?cdf[i-1]:0))/sum;if(pr<=0)return{0,0,0};const Lamp&l=Lm[id[i]];V o;
    if(l.t>2.5f){V j;do{j={r.f()*2-1,r.f()*2-1,r.f()*2-1};}while(dot(j,j)>1);w=norm(l.aim*-1+j*l.size);float c=dot(n,w);if(c<=0||shut(p,w,400))return{0,0,0};return l.c*(c/pr);}
    if(l.t>1.5f)o=l.p+AU[id[i]]*(r.f()-.5f)+AV[id[i]]*(r.f()-.5f);else{V d;do{d={r.f()*2-1,r.f()*2-1,r.f()*2-1};}while(dot(d,d)>1);o=l.p+d*l.size;}
    V d=o-p;float q2=dot(d,d),L=sqrtf(q2);w=d*(1/L);float c=dot(n,w);if(c<=0)return{0,0,0};float k=c/max(q2,.0004f);if(l.t>1.5f){float e=-dot(AN[id[i]],w);if(e<=0)return{0,0,0};k*=4*e;}else k*=face(l,w*-1);if(k<=0)return{0,0,0};if(shut(p,w,L-.004f))return{0,0,0};return l.c*(k/pr);}
static V path(V o,V d,Rng&r,int depth,bool&back,float&t0,bool&open){V L={0,0,0},th={1,1,1};back=false;open=false;for(int b=0;b<depth;b++){float t;int i=hit(o,d,t);if(!b)t0=i<0?1e9f:t;if(i<0){if(!b)open=d.y>0;return L+th*sky(d);}const Tri&q=T[i];V n=norm(cross(q.b-q.a,q.c-q.a));if(dot(n,d)>0){if(!b)back=true;return L;}L=L+th*q.em;V p=o+d*t+n*.0015f;th=th*q.alb;const Cell&c=cell(p);float cd[90],s=0;int m=(int)c.id.size();for(int k=0;k<m;k++){s+=guess(Lm[c.id[k]],c.id[k],p,n)*c.k[k];cd[k]=s;}V w;V e=lamp(p,n,r,r.f(),w,c.id,cd,m,s);L=L+th*e*(1/(float)M_PI);if(b>=1){float k=max(th.x,max(th.y,th.z));if(k<.9f){if(r.f()>k)return L;th=th*(1/k);}}V a1,a2;basis(n,a1,a2);float u=r.f(),v=r.f()*2*(float)M_PI,h=sqrtf(u);d=a1*(h*cosf(v))+a2*(h*sinf(v))+n*sqrtf(max(0.f,1-u));o=p;}return L;}
struct Out{V dir,ind,vec;float all,sky,bad;};
static inline float rad2(uint32_t i){i=(i<<16)|(i>>16);i=((i&0x55555555)<<1)|((i&0xAAAAAAAA)>>1);i=((i&0x33333333)<<2)|((i&0xCCCCCCCC)>>2);i=((i&0x0F0F0F0F)<<4)|((i&0xF0F0F0F0)>>4);i=((i&0x00FF00FF)<<8)|((i&0xFF00FF00)>>8);return i*2.3283064365386963e-10f;}
template<class PP> static Out one(PP place,V n,V c0,int spp,uint64_t seed){
    Out o{};Rng r(seed);const Cell&c=cell(c0);float cd[90],s=0;int m=(int)c.id.size();for(int k=0;k<m;k++){s+=guess(Lm[c.id[k]],c.id[k],c0,n)*c.k[k];cd[k]=s;}V a1,a2;basis(n,a1,a2);float r0=r.f(),r1=r.f(),r2=r.f();int bad=0;
    for(int i=0;i<spp;i++){V p=place(r)+n*.002f;V w;float xi=(i+r2)/spp;V e=lamp(p,n,r,xi,w,c.id,cd,m,s);if(e.x+e.y+e.z>0){o.dir=o.dir+e;float k=lum(e)/max(.12f,dot(n,w));o.vec=o.vec+w*k;o.all+=k;}
        float u=(i+.5f)/spp+r0;u-=floorf(u);float v=rad2(i)+r1;v-=floorf(v);float h=sqrtf(u),q=v*2*(float)M_PI;V d=a1*(h*cosf(q))+a2*(h*sinf(q))+n*sqrtf(max(0.f,1-u));bool back,open;float t;V L=path(p,d,r,5,back,t,open);if(back&&t<1.2f)bad++;float mx=max(L.x,max(L.y,L.z));if(mx>6)L=L*(6/mx);o.ind=o.ind+L;float cs=max(.12f,dot(n,d));float k=lum(L)*(float)M_PI/cs;o.vec=o.vec+d*k;o.all+=k;if(open)o.sky+=1;}
    float k=1.f/spp;o.dir=o.dir*(k/(float)M_PI);o.ind=o.ind*k;o.vec=o.vec*k;o.all*=k;o.sky*=k;o.bad=bad*k;return o;}
static V nearest(const Face&f,float i,float j){      // a dot outside the edge of its face takes the nearest place on it
    bool in=true;float bx=i,by=j,bd=1e9f;int sg=0;for(int k=0;k<f.n;k++){float ax=f.q[k*2],ay=f.q[k*2+1],cx=f.q[(k+1)%f.n*2],cy=f.q[(k+1)%f.n*2+1];float ex=cx-ax,ey=cy-ay,c=ex*(j-ay)-ey*(i-ax);int s=c>1e-4f?1:c<-1e-4f?-1:0;if(s){if(!sg)sg=s;else if(s!=sg)in=false;}float l=ex*ex+ey*ey,t=l>0?min(1.f,max(0.f,((i-ax)*ex+(j-ay)*ey)/l)):0;float qx=ax+ex*t,qy=ay+ey*t,d=(qx-i)*(qx-i)+(qy-j)*(qy-j);if(d<bd){bd=d;bx=qx;by=qy;}}if(in){bx=i;by=j;}return f.O+f.A*bx+f.B*by;}
int main(int n,char**a){
    string mode=a[1];area();load(a[2]);build();printf("%zu triangles, %zu block light, %zu lamps, %zu faces, %zu points\n",T.size(),Id.size(),Lm.size(),F.size(),P.size());fflush(stdout);
    if(mode=="cull"){FILE*f=fopen(a[3],"rb");int32_t m;rd(f,&m,4);vector<V> W(m);rd(f,W.data(),m*12);fclose(f);vector<uint8_t> see(F.size());atomic<int> it(0);auto g=[&]{int i;while((i=it++)<(int)F.size()){const Face&q=F[i];Rng r(i+5);V nn=norm(cross(q.A,q.B));if(dot(nn,q.N0)<0)nn=nn*-1;float cx=0,cy=0;for(int k=0;k<q.n;k++){cx+=q.q[k*2]/q.n;cy+=q.q[k*2+1]/q.n;}int st=r.next()%m;for(int k=0;k<m&&!(see[i]&1);k++){V w=W[(st+k*7919ll)%m];int e=k%(q.n+2);float x=cx,y=cy;if(e<q.n){float t=.86f;x=cx+(q.q[e*2]-cx)*t;y=cy+(q.q[e*2+1]-cy)*t;}else if(e==q.n){int z=r.next()%q.n;float t=r.f();x=cx+(q.q[z*2]-cx)*t;y=cy+(q.q[z*2+1]-cy)*t;}V p=q.O+q.A*x+q.B*y;V d=w-p;float sd=dot(d,nn);if(sd==0||(sd<0&&(see[i]&2)))continue;p=p+nn*(sd>0?.004f:-.004f);d=w-p;float l=len(d);if(!shut(p,d*(1/l),l))see[i]|=sd>0?1:2;}}};thread t(g),u(g);t.join();u.join();f=fopen(a[4],"wb");fwrite(see.data(),1,see.size(),f);fclose(f);size_t c=0;for(auto s:see)c+=s&1;printf("%zu of %zu faces can be seen\n",c,see.size());return 0;}
    int N=atoi(a[3]),spp=atoi(a[4]);string out=a[5];for(auto&l:Lm){V w=norm(l.aim),u,v;basis(w,u,v);AU.push_back(u*l.size);AV.push_back(v*l.size);AN.push_back(w);l.aim=w;}lists();{size_t q=0;for(auto&c:G)q+=c.id.size();printf("lamp lists: %.1f a cell\n",q/(double)G.size());fflush(stdout);}
    vector<Out> R((size_t)N*N);vector<int> own((size_t)N*N,-1);atomic<int> it(0);auto g=[&]{int i;while((i=it++)<(int)F.size()){const Face&f=F[i];if(i%4000==0){printf("face %d\n",i);fflush(stdout);}
        // bigger pieces get their rays spread evenly, small ones a few more
        int sp=max(8,(int)(spp*((f.w+1)*(f.h+1)<40?1.6f:1.f)));for(int j=0;j<=f.h;j++)for(int x=0;x<=f.w;x++){V c0=nearest(f,x,j);V nn=norm(f.N0+f.Na*(float)x+f.Nb*(float)j);auto pl=[&](Rng&r){return nearest(f,min((float)f.w,max(0.f,x+r.f()-.5f)),min((float)f.h,max(0.f,j+r.f()-.5f)));};size_t k=(size_t)(f.y+j)*N+f.x+x;R[k]=one(pl,nn,c0+nn*.002f,sp,k+1);own[k]=i;}}};
    thread t(g),u(g);t.join();u.join();printf("rays done\n");fflush(stdout);
    // dots that sit inside something take their neighbours' light; bounced light is smoothed inside its own face
    it=0;auto h=[&]{int i;vector<Out> A,B;while((i=it++)<(int)F.size()){const Face&f=F[i];int w=f.w+1,hh=f.h+1;A.resize(w*hh);for(int j=0;j<hh;j++)for(int x=0;x<w;x++)A[j*w+x]=R[(size_t)(f.y+j)*N+f.x+x];
        for(int p=0;p<24;p++){bool any=false;B=A;for(int j=0;j<hh;j++)for(int x=0;x<w;x++)if(B[j*w+x].bad>.35f){Out s{};float c=0;for(int dy=-1;dy<=1;dy++)for(int dx=-1;dx<=1;dx++){int X=x+dx,Y=j+dy;if(X<0||Y<0||X>=w||Y>=hh)continue;const Out&q=B[Y*w+X];if(q.bad>.35f)continue;s.dir=s.dir+q.dir;s.ind=s.ind+q.ind;s.vec=s.vec+q.vec;s.all+=q.all;s.sky+=q.sky;c++;}if(c>0){float k=1/c;Out&o=A[j*w+x];o.dir=s.dir*k;o.ind=s.ind*k;o.vec=s.vec*k;o.all=s.all*k;o.sky=s.sky*k;o.bad=0;any=true;}}if(!any)break;}
        const float K[4]={1,.80f,.42f,.14f};
        for(int ps=0;ps<4;ps++){B=A;bool hor=ps%2==0;int st=ps<2?1:2;for(int j=0;j<hh;j++)for(int x=0;x<w;x++){Out s{};float c=0;const Out&m=B[j*w+x];for(int d=-3;d<=3;d++){int X=x+(hor?d*st:0),Y=j+(hor?0:d*st);if(X<0||Y<0||X>=w||Y>=hh)continue;const Out&q=B[Y*w+X];float e=fabsf(q.sky-m.sky)+fabsf(lum(q.ind)-lum(m.ind))/(lum(m.ind)+.02f)*.5f;float k=K[abs(d)]*expf(-e*2.2f);s.ind=s.ind+q.ind*k;s.vec=s.vec+q.vec*k;s.all+=q.all*k;s.sky+=q.sky*k;c+=k;}Out&o=A[j*w+x];float k=1/c;o.ind=s.ind*k;o.vec=s.vec*k;o.all=s.all*k;o.sky=s.sky*k;}}
        B=A;for(int j=0;j<hh;j++)for(int x=0;x<w;x++){V s={0,0,0};float c=0,lm=lum(B[j*w+x].dir);for(int dy=-1;dy<=1;dy++)for(int dx=-1;dx<=1;dx++){int X=x+dx,Y=j+dy;if(X<0||Y<0||X>=w||Y>=hh)continue;float l=lum(B[Y*w+X].dir),e=(l-lm)/(max(l,lm)+.01f);float k=(dx?.55f:1)*(dy?.55f:1)*expf(-e*e*9);s=s+B[Y*w+X].dir*k;c+=k;}A[j*w+x].dir=s*(1/c);}
        for(int j=0;j<hh;j++)for(int x=0;x<w;x++)R[(size_t)(f.y+j)*N+f.x+x]=A[j*w+x];}};
    {thread t(h),u(h);t.join();u.join();}
    const float LM=6;vector<uint8_t> A((size_t)N*N*3),D((size_t)N*N*4);vector<float> hist;for(size_t k=0;k<R.size();k++){if(own[k]<0){D[k*4]=D[k*4+1]=D[k*4+2]=128;continue;}Out&o=R[k];V L=o.dir+o.ind;auto e=[&](float v){return(uint8_t)min(255.f,sqrtf(max(0.f,v)/LM)*255+.5f);};A[k*3]=e(L.x);A[k*3+1]=e(L.y);A[k*3+2]=e(L.z);if(k%97==0)hist.push_back(lum(L));
        const Face&f=F[own[k]];V nn=norm(f.N0+f.Na*(float)((k%N)-f.x)+f.Nb*(float)((k/N)-f.y));V v=o.all>1e-7f?o.vec*(1/o.all):V{0,0,0};float c=max(.22f,dot(nn,v));v=v*(1/c);float l=len(v);if(l>2)v=v*(2/l);auto q=[&](float t){return(uint8_t)min(255.f,max(0.f,t*.25f+.5f)*255+.5f);};D[k*4]=q(v.x);D[k*4+1]=q(v.y);D[k*4+2]=q(v.z);D[k*4+3]=(uint8_t)(min(1.f,o.sky)*255+.5f);}
    sort(hist.begin(),hist.end());for(float p:{.05f,.25f,.5f,.75f,.9f,.97f,.995f})printf("light at %.1f %%: %.4f\n",p*100,hist[(size_t)(p*(hist.size()-1))]);
    FILE*f=fopen((out+"/lm.raw").c_str(),"wb");fwrite(A.data(),1,A.size(),f);fclose(f);f=fopen((out+"/ld.raw").c_str(),"wb");fwrite(D.data(),1,D.size(),f);fclose(f);
    vector<float> Q(P.size()*5);it=0;auto pr=[&]{int i;while((i=it++)<(int)P.size()){V p=P[i].p,nn=norm(P[i].n);Out o=one([&](Rng&){return p;},nn,p,512,i+99991ull*7);V L=o.dir+o.ind;Q[i*5]=L.x;Q[i*5+1]=L.y;Q[i*5+2]=L.z;Q[i*5+3]=o.sky;Q[i*5+4]=o.bad;}};{thread t(pr),u(pr);t.join();u.join();}
    f=fopen((out+"/points.raw").c_str(),"wb");fwrite(Q.data(),4,Q.size(),f);fclose(f);printf("done\n");return 0;}
