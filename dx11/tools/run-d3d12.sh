#!/bin/sh
# Runs a command headless with Direct3D 12 on Linux: vkd3d-proton's d3d12 libraries and dxcompiler on the library path.
# VKD3D_PROTON_BUILD and DXC_DIR default to the folders used in external/prisma/docs/D3D12_DRIVER.md.
vkd3d=${VKD3D_PROTON_BUILD:-$HOME/tools/vkd3d-proton/build}
dxc=${DXC_DIR:-$HOME/tools/dxc}
export LD_LIBRARY_PATH=$vkd3d/libs/d3d12:$vkd3d/libs/d3d12core:$dxc/lib${LD_LIBRARY_PATH:+:$LD_LIBRARY_PATH}
export VKD3D_SHADER_CACHE_PATH=0 VKD3D_DEBUG=none RADV_PERFTEST=emulate_rt
exec env -u DISPLAY nice -n 19 "$@"
