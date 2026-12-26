# syntax=docker/dockerfile:1
# Packs the app that scripts/publish-admin.ps1 put in artifacts/admin. Build it with scripts/pack-docker.ps1.
# It uses the same folders, settings and command as the Linux packages.

FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/runtime-deps:11.0 AS folders
RUN mkdir -p /out/var/lib/entitleforge /out/etc/entitleforge

FROM mcr.microsoft.com/dotnet/runtime-deps:11.0 AS base
# Only the app's account may open the data: the key ring in it isn't encrypted.
COPY --from=folders --chown=$APP_UID:$APP_UID --chmod=0700 /out/var/lib/entitleforge /var/lib/entitleforge
# Made here, because the next lines would give a new folder the permissions of the file, and nobody could open it.
COPY --from=folders --chmod=0755 /out/etc/entitleforge /etc/entitleforge
COPY --chmod=0755 deployment/linux/entitleforge /usr/bin/entitleforge
COPY --chmod=0644 deployment/linux/appsettings.json /etc/entitleforge/appsettings.json

# Docker calls the processors amd64 and arm64; .NET calls the first one x64.
FROM base AS app-amd64
COPY --chmod=0755 artifacts/admin/linux-x64 /opt/entitleforge

FROM base AS app-arm64
COPY --chmod=0755 artifacts/admin/linux-arm64 /opt/entitleforge

FROM app-$TARGETARCH
COPY --chmod=0644 deployment/linux/appsettings.Production.json /opt/entitleforge/

# Inside the container it must listen on every address. compose.yaml decides who can reach it from outside.
ENV Urls=http://+:7080 ASPNETCORE_HTTP_PORTS=
EXPOSE 7080
# Without a named volume Docker makes one, so the signing keys outlive the container even then.
VOLUME /var/lib/entitleforge
WORKDIR /opt/entitleforge
USER $APP_UID

# The image has no curl or wget.
HEALTHCHECK --interval=30s --timeout=5s --start-period=60s --start-interval=2s CMD ["bash", "-c", \
    "exec 3<>/dev/tcp/127.0.0.1/7080 && printf 'GET /healthz HTTP/1.0\\r\\n\\r\\n' >&3 && head -n 1 <&3 | grep -q ' 200 '"]

ENTRYPOINT ["/opt/entitleforge/EntitleForge.Admin"]
