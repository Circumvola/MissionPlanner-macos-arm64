# Ubuntu 20.04 amd64 + Mono 6.12 (official stable-focal repo)
FROM --platform=linux/amd64 ubuntu:20.04

ENV DEBIAN_FRONTEND=noninteractive
ENV MONO_GC_PARAMS=nursery-size=64m
ENV MONO_REGISTRY_PATH=/tmp/mono-registry

RUN apt-get update && apt-get install -y --no-install-recommends \
    ca-certificates \
    gnupg \
    dirmngr \
    wget \
    curl \
    unzip \
    zip \
    libgdiplus \
    libgtk2.0-0 \
    libxtst6 \
    libx11-6 \
    libfontconfig1 \
    libfreetype6 \
    libgl1 \
    libglu1-mesa \
    && rm -rf /var/lib/apt/lists/*

RUN mkdir -p /tmp/mono-registry \
    && gpg --homedir /tmp --no-default-keyring --keyring gnupg-ring:/usr/share/keyrings/mono-official-archive-keyring.gpg \
      --keyserver hkp://keyserver.ubuntu.com:80 --recv-keys 3FA7E0328081BFF6A14DA29AA6A19B38D3D831EF \
    && chmod +r /usr/share/keyrings/mono-official-archive-keyring.gpg \
    && echo "deb [signed-by=/usr/share/keyrings/mono-official-archive-keyring.gpg] https://download.mono-project.com/repo/ubuntu stable-focal main" \
      > /etc/apt/sources.list.d/mono-official-stable.list \
    && apt-get update \
    && apt-get install -y --no-install-recommends mono-complete msbuild \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /src
