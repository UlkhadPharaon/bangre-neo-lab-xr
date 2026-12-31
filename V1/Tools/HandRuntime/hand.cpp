#include <onnxruntime_cxx_api.h>
#include <android/log.h>
#include <cstring>
#include <memory>
#include <stdexcept>

namespace {
Ort::Env& env() { static Ort::Env e(ORT_LOGGING_LEVEL_WARNING,"NeoHands"); return e; }
struct Model {
    Ort::SessionOptions options;
    Ort::Session session{nullptr};
    Model(const void* bytes,int len,bool palm) {
        options.SetIntraOpNumThreads(palm?2:1);
        options.SetInterOpNumThreads(1);
        options.AddConfigEntry("session.intra_op.allow_spinning","0");
        options.SetGraphOptimizationLevel(GraphOptimizationLevel::ORT_ENABLE_ALL);
        if(!palm) options.AppendExecutionProvider("XNNPACK", {{"intra_op_num_threads","2"}});
        session=Ort::Session(env(),bytes,len,options);
        __android_log_print(ANDROID_LOG_INFO,"NeoHands","%s session ready",palm?"CPU palm":"XNNPACK landmarks");
    }
};
void logError(const std::exception& e) { __android_log_print(ANDROID_LOG_ERROR,"NeoHands","%s",e.what()); }
}
#define API extern "C" __attribute__((visibility("default")))
API Model* neo_open(const void* bytes,int len,int palm) {
    try { return new Model(bytes,len,palm!=0); }
    catch(const std::exception& e) { logError(e); return nullptr; }
}
API void neo_close(Model* m) { delete m; }
API int neo_run(Model* m,float* in,int size,float* a,float* b,float* c,float* d) {
    try {
        if(!m || !in || (size!=192 && size!=224)) return 0;
        auto mem=Ort::MemoryInfo::CreateCpu(OrtArenaAllocator,OrtMemTypeDefault);
        int64_t shape[]={1,size,size,3};
        auto x=Ort::Value::CreateTensor<float>(mem,in,size*size*3,shape,4);
        const char* input[]={"input_1"};
        const char* outputs[]={"Identity","Identity_1","Identity_2","Identity_3"};
        int n=size==192?2:4;
        auto values=m->session.Run(Ort::RunOptions{nullptr},input,&x,1,outputs,n);
        float* dest[]={a,b,c,d};
        size_t lengths[]={size==192?36288u:63u,size==192?2016u:1u,1,63};
        for(int i=0;i<n;i++) {
            auto info=values[i].GetTensorTypeAndShapeInfo();
            if(!dest[i] || info.GetElementType()!=ONNX_TENSOR_ELEMENT_DATA_TYPE_FLOAT ||
               info.GetElementCount()!=lengths[i]) return 0;
            std::memcpy(dest[i],values[i].GetTensorData<float>(),lengths[i]*sizeof(float));
        }
        return 1;
    } catch(const std::exception& e) { logError(e); return 0; }
}
API Model* zip_open(const void* bytes,int len) {
    try {return new Model(bytes,len,true);}
    catch(const std::exception& e){logError(e);return nullptr;}
}
API int zip_run(Model* m,float* rgb,float* z) {
    try {
        auto mem=Ort::MemoryInfo::CreateCpu(OrtArenaAllocator,OrtMemTypeDefault);
        int64_t shape[]={1,3,256,256},outshape[]={1,1,256,256};
        auto x=Ort::Value::CreateTensor<float>(mem,rgb,196608,shape,4);
        auto y=Ort::Value::CreateTensor<float>(mem,z,65536,outshape,4);
        const char* input[]={"pixel_values"}; const char* output[]={"predicted_depth"};
        m->session.Run(Ort::RunOptions{nullptr},input,&x,1,output,&y,1);
        return 1;
    } catch(const std::exception& e){logError(e);return 0;}
}
