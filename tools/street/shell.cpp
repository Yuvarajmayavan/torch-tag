// A tree of boxes round the triangles that stop bullets.   shell tris.raw out.bytes      (tris.raw: int n, then n times 9 floats and n bytes material)
#include <cstdio>
#include <cstdlib>
#include <cstdint>
#include <cmath>
#include <vector>
#include <algorithm>
using namespace std;
struct T{float v[9],c[3],lo[3],hi[3];uint8_t m;};struct N{float lo[3],hi[3];int a;int n;};vector<T> t;vector<N> o;
static float area(const float*l,const float*h){float x=max(0.f,h[0]-l[0]),y=max(0.f,h[1]-l[1]),z=max(0.f,h[2]-l[2]);return x*y+y*z+z*x;}
int build(int a,int b){int me=o.size();o.push_back(N());N q;for(int k=0;k<3;k++){q.lo[k]=1e9;q.hi[k]=-1e9;}float cl[3]={1e9,1e9,1e9},ch[3]={-1e9,-1e9,-1e9};for(int i=a;i<b;i++)for(int k=0;k<3;k++){q.lo[k]=min(q.lo[k],t[i].lo[k]);q.hi[k]=max(q.hi[k],t[i].hi[k]);cl[k]=min(cl[k],t[i].c[k]);ch[k]=max(ch[k],t[i].c[k]);}
    int n=b-a;q.a=a;q.n=n;if(n>2){const int B=24;float best=n*area(q.lo,q.hi)*1.f;int bx=-1,bk=0;for(int x=0;x<3;x++){float w=ch[x]-cl[x];if(w<1e-5)continue;int c[B]={0};float l[B][3],h[B][3];for(int i=0;i<B;i++)for(int k=0;k<3;k++){l[i][k]=1e9;h[i][k]=-1e9;}for(int i=a;i<b;i++){int s=min(B-1,(int)((t[i].c[x]-cl[x])/w*B));c[s]++;for(int k=0;k<3;k++){l[s][k]=min(l[s][k],t[i].lo[k]);h[s][k]=max(h[s][k],t[i].hi[k]);}}
        float ra[B];int rc[B];float L[3]={1e9,1e9,1e9},H[3]={-1e9,-1e9,-1e9};int m=0;for(int i=B-1;i>0;i--){m+=c[i];for(int k=0;k<3;k++){L[k]=min(L[k],l[i][k]);H[k]=max(H[k],h[i][k]);}ra[i]=m?area(L,H):0;rc[i]=m;}for(int k=0;k<3;k++){L[k]=1e9;H[k]=-1e9;}m=0;for(int i=0;i<B-1;i++){m+=c[i];for(int k=0;k<3;k++){L[k]=min(L[k],l[i][k]);H[k]=max(H[k],h[i][k]);}if(!m||!rc[i+1])continue;float s=area(L,H)*m+ra[i+1]*rc[i+1]+area(q.lo,q.hi)*.9f;if(s<best||bx<0&&n>8){best=s;bx=x;bk=i;}}}
        if(bx>=0){float w=ch[bx]-cl[bx];auto it=partition(t.begin()+a,t.begin()+b,[&](const T&e){return min(B-1,(int)((e.c[bx]-cl[bx])/w*B))<=bk;});int m=it-t.begin();if(m>a&&m<b){q.n=0;build(a,m);q.a=build(m,b);}}}
    o[me]=q;return me;}
int main(int c,char**v){FILE*f=fopen(v[1],"rb");int n;if(!f||fread(&n,4,1,f)!=1)return 1;t.resize(n);for(auto&e:t)if(fread(e.v,4,9,f)!=9)return 1;for(auto&e:t)if(fread(&e.m,1,1,f)!=1)return 1;fclose(f);float lo[3]={1e9,1e9,1e9},hi[3]={-1e9,-1e9,-1e9};for(auto&e:t)for(int k=0;k<3;k++){e.lo[k]=min(e.v[k],min(e.v[3+k],e.v[6+k]));e.hi[k]=max(e.v[k],max(e.v[3+k],e.v[6+k]));e.c[k]=(e.lo[k]+e.hi[k])/2;lo[k]=min(lo[k],e.lo[k]);hi[k]=max(hi[k],e.hi[k]);}
    build(0,n);float st[3];for(int k=0;k<3;k++)st[k]=(hi[k]-lo[k])/65000;auto Q=[&](float x,int k,int d){return (uint16_t)max(0,min(65535,(int)floor((x-lo[k])/st[k]+.5f)+d));};f=fopen(v[2],"wb");fwrite("SDB1",1,4,f);fwrite(lo,4,3,f);fwrite(st,4,3,f);int nn=o.size();fwrite(&n,4,1,f);fwrite(&nn,4,1,f);
    for(auto&e:t)for(int j=0;j<3;j++)for(int k=0;k<3;k++){uint16_t q=Q(e.v[j*3+k],k,0);fwrite(&q,2,1,f);}for(auto&e:o){for(int k=0;k<3;k++){uint16_t q=Q(e.lo[k],k,-1);fwrite(&q,2,1,f);}for(int k=0;k<3;k++){uint16_t q=Q(e.hi[k],k,1);fwrite(&q,2,1,f);}}for(auto&e:o)fwrite(&e.a,4,1,f);for(auto&e:o){uint8_t q=min(255,e.n);fwrite(&q,1,1,f);}for(auto&e:t)fwrite(&e.m,1,1,f);fclose(f);int deep=0,big=0;for(auto&e:o)big=max(big,e.n);printf("%d triangles, %d boxes, most in one %d, step %.1f mm\n",n,nn,big,st[0]*1000);return 0;}
