// Takes single bright dots out of the light map. Only dots of the same surface are compared, so no surface takes light from another.
//   dots N lm.raw own.raw out.raw      (lm: 3 bytes a dot, own: int32 number of the surface, -1 nobody)
#include <cstdio>
#include <cstdlib>
#include <cstdint>
#include <vector>
#include <algorithm>
#include <thread>
using namespace std;
int main(int c,char**a){int N=atoi(a[1]);vector<uint8_t> L((size_t)N*N*3),R;vector<int32_t> O((size_t)N*N);FILE*f=fopen(a[2],"rb");if(!f||fread(L.data(),1,L.size(),f)!=L.size())return 1;fclose(f);f=fopen(a[3],"rb");if(!f||fread(O.data(),4,O.size(),f)!=O.size())return 1;fclose(f);
    // the border round every surface belongs to it too
    for(int k=0;k<3;k++){vector<int32_t> P=O;for(int y=0;y<N;y++)for(int x=0;x<N;x++){size_t i=(size_t)y*N+x;if(O[i]>=0)continue;for(int j=-1;j<2&&P[i]<0;j++)for(int h=-1;h<2;h++){int X=x+h,Y=y+j;if(X<0||Y<0||X>=N||Y>=N)continue;int o=O[(size_t)Y*N+X];if(o>=0){P[i]=o;break;}}}O.swap(P);}
    auto lum=[&](size_t i){return L[i*3]*.3f+L[i*3+1]*.59f+L[i*3+2]*.11f;};long n=0;
    for(int p=0;p<3;p++){R=L;long cnt[2]={0,0};auto go=[&](int t){for(int y=t;y<N;y+=2)for(int x=0;x<N;x++){size_t i=(size_t)y*N+x;int o=O[i];if(o<0)continue;pair<float,size_t> q[25];int m=0;for(int j=-2;j<3;j++)for(int h=-2;h<3;h++){int X=x+h,Y=y+j;if((!h&&!j)||X<0||Y<0||X>=N||Y>=N)continue;size_t k=(size_t)Y*N+X;if(O[k]==o)q[m++]={lum(k),k};}if(m<5)continue;nth_element(q,q+m/2,q+m);float v=lum(i),w=q[m/2].first;if(v>w*1.20f+5||v<w*.72f-8){size_t k=q[m/2].second;for(int b=0;b<3;b++)R[i*3+b]=L[k*3+b];cnt[t]++;}}};thread t(go,0);go(1);t.join();L.swap(R);printf("%ld ",cnt[0]+cnt[1]);n+=cnt[0]+cnt[1];}
    f=fopen(a[4],"wb");fwrite(L.data(),1,L.size(),f);fclose(f);printf("dots changed\n");return 0;}
