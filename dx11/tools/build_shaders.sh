#!/bin/sh
here=$(cd "$(dirname "$0")" && pwd)
root=$(cd "$here/../.." && pwd)
glslang=${GLSLANG:-glslangValidator}
spirvcross=${SPIRV_CROSS:-$root/build/external/prisma/spirv-cross/spirv-cross}
for source in "$here"/../Tutorial*/shaders/*.vert "$here"/../Tutorial*/shaders/*.frag "$here"/../Tutorial*/shaders/*.geom "$here"/../compute/*/shaders/*.comp "$here"/../compute/*/shaders/*.vert "$here"/../compute/*/shaders/*.geom "$here"/../compute/*/shaders/*.frag "$here"/../shadows/*/shaders/*.vert "$here"/../shadows/*/shaders/*.frag "$here"/../hdr/*/shaders/*.vert "$here"/../hdr/*/shaders/*.frag "$here"/../hdr/*/shaders/*.comp "$here"/../oit/*/shaders/*.vert "$here"/../oit/*/shaders/*.frag "$here"/../oit/*/shaders/*.comp "$here"/../d3d9/*/shaders/*.vert "$here"/../d3d9/*/shaders/*.frag "$here"/../tessellation/*/shaders/*.vert "$here"/../tessellation/*/shaders/*.tesc "$here"/../tessellation/*/shaders/*.tese "$here"/../tessellation/*/shaders/*.frag "$here"/../tessellation/*/shaders/*.geom "$here"/../common/shaders/*.vert "$here"/../common/shaders/*.frag; do
    [ -f "$source" ] || continue
    python3 -I "$root/external/prisma/bindings/zenc/tools/shaderpack.py" --glslang "$glslang" --spirv-cross "$spirvcross" "$source" "$source.zps" || exit 1
done
