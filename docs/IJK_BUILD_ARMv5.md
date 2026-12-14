# IJK armv5 构建记录（2026-12-14）

WSL: Ubuntu-22.04
NDK: /root/ijk/android-ndk-r16b

## 踩坑

1. 工具链可执行位丢失

```bash
chmod +x /root/ijk/android-ndk-r16b/toolchains/*/prebuilt/linux-x86_64/bin/*
chmod +x /root/ndk14/toolchains/*/prebuilt/linux-x86_64/bin/*
```

2. do-compile-ffmpeg.sh 里 FF_TOOLCHAIN_PATH 被写死成 x86_64 工具链，导致 make install 时找不到 arm ranlib。构建时用：

```bash
export PATH=/root/ijk/android-ndk-r16b/toolchains/arm-linux-androideabi-4.9/prebuilt/linux-x86_64/bin:$PATH
```

3. ffmpeg install 没有把 config.h 复制到输出 include：

```bash
cp /root/ijk/ijkplayer-master/android/contrib/ffmpeg-armv5/config.h \
   /root/ijk/ijkplayer-master/android/contrib/build/ffmpeg-armv5/output/include/libffmpeg/config.h
```

4. jni/ffmpeg/libffmpeg 软链：

```bash
cd /root/ijk/ijkplayer-master/android/ijkplayer/ijkplayer-armv5/src/main/jni/ffmpeg
ln -sfn ../../../../../contrib/build/ffmpeg-armv5/output/include/libffmpeg libffmpeg
```

5. output/libijkffmpeg.so 软链到 shared/lib/libijkffmpeg.so

## 构建

```bash
cd /root/ijk/ijkplayer-master/android/contrib
export ANDROID_NDK=/root/ijk/android-ndk-r16b
bash compile-ffmpeg.sh armv5
# 若 install 报 ranlib/权限，手动：
cd /root/ijk/ijkplayer-master/android/contrib/ffmpeg-armv5
PATH=/root/ijk/android-ndk-r16b/toolchains/arm-linux-androideabi-4.9/prebuilt/linux-x86_64/bin:$PATH make install
cp config.h ../build/ffmpeg-armv5/output/include/libffmpeg/config.h

cd /root/ijk/ijkplayer-master/android
bash compile-ijk.sh armv5
```

产物：

```
/root/ijk/ijkplayer-master/android/ijkplayer/ijkplayer-armv5/src/main/libs/armeabi/
libijkffmpeg.so
libijksdl.so
libijkplayer.so
```

## 当前状态

- FFmpeg armv5 构建链已恢复
- IJK armv5 baseline 编译通过
- 尚未加入 setDashDataSource
- 尚未替换 App 内 jniLibs