#include "src/logic.h"
#include <cassert>
int main(){
    long x[]={4998,5000,5002,9800,4999};
    assert(waterGrams(x,1000,10,150)==250);
    assert(waterGrams(x,1000,10,500)==0);
    Contact c;
    assert(!c.changed(true,0));assert(!c.changed(false,10));
    assert(!c.changed(true,20));assert(!c.changed(true,69));
    assert(c.changed(true,70));assert(c.stable);
}
