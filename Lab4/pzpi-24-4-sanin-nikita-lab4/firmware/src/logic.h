#pragma once
#include <algorithm>
#include <cmath>
#include <stdint.h>

inline long waterGrams(long (&values)[5],long zero,float scale,float tare){
    std::sort(values,values+5);
    float gross=(values[2]-zero)/scale;
    return std::max(0L,std::lround(gross-tare));
}

struct Contact {
    bool stable=false,raw=false;
    uint32_t since=0;
    bool changed(bool value,uint32_t now){
        if(raw!=value){raw=value;since=now;}
        if(raw==stable || now-since<50) return false;
        stable=raw;
        return true;
    }
};
