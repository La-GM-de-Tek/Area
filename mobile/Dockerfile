# Construit l'APK Android (mêmes étapes que scripts/ci/build-apk.sh), puis le copie dans le volume partagé /apk que le web sert sur /client.apk.
FROM node:24-bookworm AS build

RUN apt-get update \
	&& apt-get install -y --no-install-recommends openjdk-17-jdk-headless unzip \
	&& rm -rf /var/lib/apt/lists/*

ENV ANDROID_HOME=/opt/android-sdk
ENV PATH="${ANDROID_HOME}/cmdline-tools/latest/bin:${PATH}"

# Outils en ligne de commande du SDK ; Gradle télécharge ensuite lui-même la plateforme, les build-tools et le NDK demandés par le projet,
# à condition que les licences soient acceptées. Les versions plus récentes (>= 17093898) n'écrivent plus ANDROID_HOME/licenses : Gradle refuse alors le téléchargement.
ARG CMDLINE_TOOLS=commandlinetools-linux-13114758_latest.zip
ARG CMDLINE_TOOLS_SHA1=5fdcc763663eefb86a5b8879697aa6088b041e70
RUN curl -fsSL -o /tmp/tools.zip "https://dl.google.com/android/repository/${CMDLINE_TOOLS}" \
	&& echo "${CMDLINE_TOOLS_SHA1}  /tmp/tools.zip" | sha1sum -c - \
	&& mkdir -p "${ANDROID_HOME}/cmdline-tools" \
	&& unzip -q /tmp/tools.zip -d "${ANDROID_HOME}/cmdline-tools" \
	&& mv "${ANDROID_HOME}/cmdline-tools/cmdline-tools" "${ANDROID_HOME}/cmdline-tools/latest" \
	&& rm /tmp/tools.zip \
	&& (yes | sdkmanager --licenses >/dev/null || true) \
	&& test -f "${ANDROID_HOME}/licenses/android-sdk-license"

WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci

COPY . .
# arm64-v8a pour les téléphones, x86_64 pour les émulateurs : deux ABI au lieu de quatre divisent le temps de build.
RUN CI=1 npx --no-install expo prebuild --platform android --no-install --clean \
	&& cd android \
	&& ./gradlew assembleRelease --no-daemon --console=plain -PreactNativeArchitectures=arm64-v8a,x86_64 \
	&& mkdir -p /out \
	&& cp app/build/outputs/apk/release/app-release.apk /out/client.apk \
	&& unzip -l /out/client.apk | grep -q ' AndroidManifest.xml$'

FROM busybox:stable
COPY --from=build /out/client.apk /client.apk
CMD ["cp", "/client.apk", "/apk/client.apk"]
