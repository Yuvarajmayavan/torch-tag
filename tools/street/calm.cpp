// Takes the grain out of the light map: every dot becomes the mean of its neighbours on the same surface that are about as bright, so edges of
// shadows stay sharp. The directions of the light are smoothed with the same weights.
//   calm N lm.raw ld.raw own.raw lm_out.raw ld_out.raw       (lm: 3 bytes a dot, ld: 4, own: int32 number of the surface with its border, -1 nobody)
#include <cstdio>
#include <cstdlib>
#include <cstdint>
#include <cmath>
#include <vector>
#include <thread>
using namespace std;
template<class T> static bool get(const char*f,vector<T>&v){FILE*h=fopen(f,"rb");if(!h)return false;bool ok=fread(v.data(),sizeof(T),v.size(),h)==v.size();fclose(h);return ok;}
int main(int c,char**a)
{
    int N=atoi(a[1]);size_t M=(size_t)N*N;vector<uint8_t> l8(M*3),d8(M*4);vector<int32_t> O(M);if(!get(a[2],l8)||!get(a[3],d8)||!get(a[4],O))return 1;
    for(int k=0;k<1;k++){vector<int32_t> P=O;for(int y=0;y<N;y++)for(int x=0;x<N;x++){size_t i=(size_t)y*N+x;if(O[i]>=0)continue;for(int j=-1;j<2&&P[i]<0;j++)for(int h=-1;h<2;h++){int X=x+h,Y=y+j;if(X<0||Y<0||X>=N||Y>=N)continue;int o=O[(size_t)Y*N+X];if(o>=0){P[i]=o;break;}}}O=P;}
    vector<float> L(l8.begin(),l8.end()),D(d8.begin(),d8.end()),L2(L),D2(D);const int R=3;float sp[2*R+1][2*R+1];
    for(int p=0;p<4;p++)          // the last time only a little, whatever the brightness: no stairs along the edges of shadows
    {
        float ss=p==3?.62f:p==0?1.3f:1.9f,sr=p==3?400.f:p==0?16.f:9.f;for(int j=-R;j<=R;j++)for(int h=-R;h<=R;h++)sp[j+R][h+R]=exp(-(j*j+h*h)/(2*ss*ss));
        auto go=[&](int t){for(int y=t;y<N;y+=2)for(int x=0;x<N;x++)
        {
            size_t i=(size_t)y*N+x;int o=O[i];if(o<0)continue;float*q=&L[i*3];float s[8]={0},w0=0;
            for(int j=-R;j<=R;j++){int Y=y+j;if(Y<0||Y>=N)continue;for(int h=-R;h<=R;h++){int X=x+h;if(X<0||X>=N)continue;size_t k=(size_t)Y*N+X;if(O[k]!=o)continue;float*r=&L[k*3];float dr=r[0]-q[0],dg=r[1]-q[1],db=r[2]-q[2],e=(dr*dr*.3f+dg*dg*.59f+db*db*.11f)/(2*sr*sr);if(e>8)continue;float w=sp[j+R][h+R]*exp(-e);w0+=w;for(int m=0;m<3;m++)s[m]+=w*r[m];for(int m=0;m<4;m++)s[3+m]+=w*D[k*4+m];}}
            if(w0<=0)continue;for(int m=0;m<3;m++)L2[i*3+m]=s[m]/w0;for(int m=0;m<4;m++)D2[i*4+m]=s[3+m]/w0;
        }};
        thread A(go,0),B(go,1);A.join();B.join();L.swap(L2);D.swap(D2);L2=L;D2=D;
    }
    for(size_t i=0;i<M*3;i++)l8[i]=(uint8_t)fmin(255,fmax(0,L[i]+.5f));for(size_t i=0;i<M*4;i++)d8[i]=(uint8_t)fmin(255,fmax(0,D[i]+.5f));
    FILE*f=fopen(a[5],"wb");fwrite(l8.data(),1,l8.size(),f);fclose(f);f=fopen(a[6],"wb");fwrite(d8.data(),1,d8.size(),f);fclose(f);printf("grain taken out\n");return 0;
}
