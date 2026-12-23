// The game calls these functions of Android straight from C# (SteadyView.cs, PhoneWork.cs, Cores.cs), where no compiler checks the
// names, the arguments or where a number lies in a sensor's message. Here the NDK's own headers and libraries do.
#define _GNU_SOURCE
#include <android/looper.h>
#include <android/sensor.h>
#include <stddef.h>
#include <stdint.h>
#include <pthread.h>
#include <sched.h>
#include <sys/resource.h>
#include <time.h>
#include <unistd.h>
_Static_assert(sizeof(ASensorEvent) == 104, "One"); _Static_assert(offsetof(ASensorEvent, type) == 8, "type"); _Static_assert(offsetof(ASensorEvent, timestamp) == 16, "ns"); _Static_assert(offsetof(ASensorEvent, data) == 24, "w");
_Static_assert(ASENSOR_TYPE_GYROSCOPE == 4, "gyroscope"); _Static_assert(ALOOPER_PREPARE_ALLOW_NON_CALLBACKS == 1, "prepare"); _Static_assert(ALOOPER_POLL_ERROR == -4, "error"); _Static_assert(sizeof(struct timespec) == 16 && sizeof(long) == 8 && sizeof(clockid_t) == 4 && sizeof(pid_t) == 4, "sizes");
ALooper *(*a1)(int) = ALooper_prepare; int (*a2)(int, int *, int *, void **) = ALooper_pollOnce;
ASensorManager *(*b1)(void) = ASensorManager_getInstance; ASensor const *(*b2)(ASensorManager *, int) = ASensorManager_getDefaultSensor;
ASensorEventQueue *(*b3)(ASensorManager *, ALooper *, int, ALooper_callbackFunc, void *) = ASensorManager_createEventQueue; int (*b4)(ASensorEventQueue *, ASensor const *) = ASensorEventQueue_enableSensor; int (*b5)(ASensorEventQueue *, ASensor const *) = ASensorEventQueue_disableSensor;
int (*b6)(ASensorEventQueue *, ASensor const *, int32_t) = ASensorEventQueue_setEventRate; ssize_t (*b7)(ASensorEventQueue *, ASensorEvent *, size_t) = ASensorEventQueue_getEvents;
int (*c1)(clockid_t, struct timespec *) = clock_gettime; pid_t (*c2)(void) = gettid; int (*c3)(pid_t, size_t, const cpu_set_t *) = sched_setaffinity;
#if __ANDROID_API__ >= 33
#include <android/performance_hint.h>
ASensorManager *(*d1)(const char *) = ASensorManager_getInstanceForPackage; APerformanceHintManager *(*d2)(void) = APerformanceHint_getManager; APerformanceHintSession *(*d3)(APerformanceHintManager *, const int32_t *, size_t, int64_t) = APerformanceHint_createSession;
int (*d4)(APerformanceHintSession *, int64_t) = APerformanceHint_reportActualWorkDuration; void (*d5)(APerformanceHintSession *) = APerformanceHint_closeSession;
#endif
// the clock of another thread of the same program, as PhoneWork.cs makes it out of the thread's number
int main(void) { clockid_t c; pthread_getcpuclockid(pthread_self(), &c); return c == ((~gettid() << 3) | 6) ? 0 : 1; }
