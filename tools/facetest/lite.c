#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <unistd.h>
#include <stdint.h>
typedef struct { size_t n; char* d; } T; typedef struct { int id, no; T in, out[8]; } I; static FILE *w,*r; static int nm;
static void start(void){ if(w)return; int a[2],b[2]; pipe(a); pipe(b); if(fork()==0){ dup2(a[0],0); dup2(b[1],1); close(a[1]); close(b[0]); execlp("python3","python3","./srv.py",(char*)0); _exit(1);} close(a[0]); close(b[1]); w=fdopen(a[1],"w"); r=fdopen(b[0],"r"); }
void* TfLiteModelCreate(const void* d,size_t n){ start(); I* i=calloc(1,sizeof(I)); i->id=nm++; char p[64]; sprintf(p,"./m%d.tflite",i->id); FILE* f=fopen(p,"wb"); fwrite(d,1,n,f); fclose(f); fprintf(w,"L %s\n",p); fflush(w); if(fscanf(r,"%zu %d",&i->in.n,&i->no)!=2) return 0; for(int k=0;k<i->no;k++){ fscanf(r,"%zu",&i->out[k].n); i->out[k].d=malloc(i->out[k].n);} i->in.d=malloc(i->in.n); return i; }
void TfLiteModelDelete(void* m){} void* TfLiteInterpreterOptionsCreate(void){return malloc(8);} void TfLiteInterpreterOptionsSetNumThreads(void*o,int n){} void TfLiteInterpreterOptionsDelete(void*o){free(o);}
void* TfLiteInterpreterCreate(void*m,void*o){return m;} void TfLiteInterpreterDelete(void*i){} int TfLiteInterpreterAllocateTensors(void*i){return 0;}
void* TfLiteInterpreterGetInputTensor(I*i,int k){return &i->in;} void* TfLiteInterpreterGetOutputTensor(I*i,int k){return &i->out[k];} size_t TfLiteTensorByteSize(T*t){return t->n;}
int TfLiteTensorCopyFromBuffer(T*t,const void*s,size_t n){ if(n!=t->n){fprintf(stderr,"input size %zu, model wants %zu\n",n,t->n);return 1;} memcpy(t->d,s,n); return 0; } int TfLiteTensorCopyToBuffer(T*t,void*d,size_t n){ if(n!=t->n){fprintf(stderr,"output size %zu, model has %zu\n",n,t->n);return 1;} memcpy(d,t->d,n); return 0; }
int TfLiteInterpreterInvoke(I*i){ FILE*f=fopen("./in.bin","wb"); fwrite(i->in.d,1,i->in.n,f); fclose(f); fprintf(w,"R %d\n",i->id); fflush(w); char b[16]; if(fscanf(r,"%15s",b)!=1)return 1; f=fopen("./out.bin","rb"); for(int k=0;k<i->no;k++) fread(i->out[k].d,1,i->out[k].n,f); fclose(f); return 0; }
