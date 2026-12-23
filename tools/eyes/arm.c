// The person finder's two models, run with the app's own library on a real ARM chip (GitHub's arm64 machine, inside Android's
// C library from termux-docker): how long one look takes, whether half precision is used, whether its answers are the same, and
// whether the library's helper threads stay on the cores the finder thread was given. See .github/workflows/eyes-arm.yml
#define _GNU_SOURCE
#include <dirent.h>
#include <dlfcn.h>
#include <math.h>
#include <sched.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <time.h>
typedef void *P;
static P lib; static P S(const char *n) { P p = dlsym(lib, n); if (!p) printf("no %s\n", n); return p; }
static double now() { struct timespec t; clock_gettime(CLOCK_MONOTONIC, &t); return t.tv_sec * 1e3 + t.tv_nsec * 1e-6; }
static unsigned char *load(const char *f, size_t *n) { FILE *h = fopen(f, "rb"); if (!h) { printf("no file %s\n", f); exit(1); } fseek(h, 0, 2); *n = ftell(h); rewind(h); unsigned char *b = malloc(*n); if (fread(b, 1, *n, h) != *n) exit(1); fclose(h); return b; }
typedef struct { P it, o, m, d, in; } Net;
static P (*mk)(const void *, size_t), (*onew)(void), (*inew)(P, P), (*intensor)(P, int), (*outtensor)(P, int), (*xnew)(const void *); static void (*othr)(P, int), (*oadd)(P, P), (*idel)(P), (*odel)(P), (*mdel)(P), (*xdel)(P); static int (*alloc)(P), (*invoke)(P), (*from)(P, const void *, size_t), (*to)(P, void *, size_t); static size_t (*size)(P); static int (*xflags)(P);
// own: 0 the way the app does it, 1 an XNNPACK delegate of our own with these flags
static Net make(const unsigned char *b, size_t n, int threads, int own, uint32_t flags)
{
    Net r = {0}; r.m = mk(b, n); r.o = onew(); othr(r.o, threads); if (own) { static uint64_t opt[64]; memset(opt, 0, sizeof opt); ((int32_t *)opt)[0] = threads; ((uint32_t *)opt)[1] = flags; r.d = xnew(opt); if (r.d) oadd(r.o, r.d); else printf("delegate refused\n"); }
    r.it = inew(r.m, r.o); if (!r.it || alloc(r.it)) { printf("could not start\n"); exit(2); } r.in = intensor(r.it, 0); return r;
}
static void drop(Net n) { idel(n.it); odel(n.o); mdel(n.m); if (n.d) xdel(n.d); }
static double speed(Net n, const void *x, size_t sz) { from(n.in, x, sz); for (int i = 0; i < 4; i++) invoke(n.it); double best = 1e9, sum = 0; for (int i = 0; i < 24; i++) { double a = now(); from(n.in, x, sz); invoke(n.it); double d = now() - a; sum += d; if (d < best) best = d; } return sum / 24; }
int main(int c, char **v)
{
    lib = dlopen(v[1], RTLD_NOW); if (!lib) { printf("%s\n", dlerror()); return 1; }
    mk = S("TfLiteModelCreate"); onew = S("TfLiteInterpreterOptionsCreate"); othr = S("TfLiteInterpreterOptionsSetNumThreads"); oadd = S("TfLiteInterpreterOptionsAddDelegate"); inew = S("TfLiteInterpreterCreate"); alloc = S("TfLiteInterpreterAllocateTensors"); invoke = S("TfLiteInterpreterInvoke"); intensor = S("TfLiteInterpreterGetInputTensor"); outtensor = S("TfLiteInterpreterGetOutputTensor"); from = S("TfLiteTensorCopyFromBuffer"); to = S("TfLiteTensorCopyToBuffer"); size = S("TfLiteTensorByteSize"); idel = S("TfLiteInterpreterDelete"); odel = S("TfLiteInterpreterOptionsDelete"); mdel = S("TfLiteModelDelete"); xnew = S("TfLiteXNNPackDelegateCreate"); xdel = S("TfLiteXNNPackDelegateDelete"); xflags = S("TfLiteXNNPackDelegateGetFlags");
    size_t nf, no, np; unsigned char *finder = load(v[2], &nf), *outline = load(v[3], &no), *pic = load(v[4], &np); if (np != 256 * 256 * 3) return 3;
    static float crop[256 * 256 * 3]; for (size_t i = 0; i < np; i++) crop[i] = pic[i] / 255.f; static unsigned char small[300 * 300 * 3]; for (int y = 0; y < 300; y++) for (int x = 0; x < 300; x++) for (int k = 0; k < 3; k++) small[(y * 300 + x) * 3 + k] = pic[(y * 256 / 300 * 256 + x * 256 / 300) * 3 + k];
    // the same model without the note "half precision is fine"
    unsigned char *full = malloc(no); memcpy(full, outline, no); int cut = 0; for (size_t i = 0; i + 11 < no; i++) if (!memcmp(full + i, "fp16accfp32", 11)) { memcpy(full + i, "none", 4); cut++; } printf("note in the model: %d\n", cut);
    char ln[2048]; FILE *cpu = fopen("/proc/cpuinfo", "r"); while (cpu && fgets(ln, sizeof ln, cpu)) if (!strncmp(ln, "Features", 8)) { printf("chip: half precision %s, dot product %s, matrix %s\n", strstr(ln, "asimdhp") ? "yes" : "no", strstr(ln, "asimddp") ? "yes" : "no", strstr(ln, "i8mm") ? "yes" : "no"); break; }
    static float A[65536], B[65536], C[65536], la[195], lb[195], lc[195];
    for (int t = 1; t <= 4; t++)
    {
        Net f = make(finder, nf, t, 0, 0), a = make(outline, no, t, 0, 0), b = make(full, no, t, 0, 0), d = make(full, no, t, 1, 4);
        printf("%d threads: finder %.1f ms   outline: as in the app %.1f, full precision %.1f, half forced %.1f ms\n", t, speed(f, small, sizeof small), speed(a, crop, sizeof crop), speed(b, crop, sizeof crop), speed(d, crop, sizeof crop));
        if (t == 2)
        {
            to(outtensor(a.it, 2), A, sizeof A); to(outtensor(b.it, 2), B, sizeof B); to(outtensor(d.it, 2), C, sizeof C); to(outtensor(a.it, 0), la, sizeof la); to(outtensor(b.it, 0), lb, sizeof lb); to(outtensor(d.it, 0), lc, sizeof lc); float sure[3]; to(outtensor(a.it, 1), sure, 4); to(outtensor(b.it, 1), sure + 1, 4); to(outtensor(d.it, 1), sure + 2, 4);
            int in = 0, ab = 0, cb = 0, ac = 0; for (int i = 0; i < 65536; i++) { in += B[i] > .5f; ab += (A[i] > .5f) != (B[i] > .5f); cb += (C[i] > .5f) != (B[i] > .5f); ac += A[i] != C[i]; } float ma = 0, mc = 0; for (int i = 0; i < 33 * 5; i++) if (i % 5 < 2) { ma = fmaxf(ma, fabsf(la[i] - lb[i])); mc = fmaxf(mc, fabsf(lc[i] - lb[i])); }
            printf("person sure: app %.3f full %.3f half %.3f   outline %d points; different from full precision: app %d, half %d; joints moved at most: app %.2f, half %.2f of 256; app the same as half forced: %s\n", sure[0], sure[1], sure[2], in, ab, cb, ma, mc, ac == 0 ? "yes" : "no");
        }
        drop(f); drop(a); drop(b); drop(d);
    }
    // do the helper threads stay where the finder thread was put?
    cpu_set_t s; CPU_ZERO(&s); CPU_SET(1, &s); CPU_SET(2, &s); printf("put on cores 1-2: %d\n", sched_setaffinity(0, sizeof s, &s)); Net a = make(outline, no, 2, 0, 0); speed(a, crop, sizeof crop);
    DIR *dir = opendir("/proc/self/task"); struct dirent *e; while ((e = readdir(dir))) if (e->d_name[0] != '.') { char p[600]; snprintf(p, sizeof p, "/proc/self/task/%s/status", e->d_name); FILE *h = fopen(p, "r"); char nm[64] = ""; while (h && fgets(ln, sizeof ln, h)) { if (!strncmp(ln, "Name:", 5)) sscanf(ln + 5, "%63s", nm); if (!strncmp(ln, "Cpus_allowed_list:", 18)) printf("  thread %s: cores %s", nm, ln + 18); } if (h) fclose(h); }
    drop(a); printf("DONE\n"); return 0;
}
