FROM mcr.microsoft.com/dotnet/sdk:8.0-bookworm-slim AS build
WORKDIR /src
COPY . .
RUN set -e; for project in SwiftMart.Services.*API SwiftMart.Web; do \
        dotnet publish "$project" -c Release -o "/out/$project" --no-self-contained; \
    done
# Share identical assemblies across the API processes on small instances.
RUN hardlink --ignore-time --respect-name --include '\.dll$' /out

FROM mcr.microsoft.com/dotnet/aspnet:8.0-bookworm-slim AS runtime
FROM postgres:16-bookworm
COPY --from=runtime /etc/ssl/certs/ca-certificates.crt /etc/ssl/certs/ca-certificates.crt
COPY --from=runtime /usr/share/dotnet /usr/share/dotnet
ENV PATH="/usr/share/dotnet:${PATH}"
WORKDIR /app
COPY --from=build --chown=postgres:postgres /out/ ./
RUN ln -s /app/SwiftMart.Services.ProductAPI/wwwroot/ProductImages SwiftMart.Web/wwwroot/ProductImages
COPY deploy/start.sh deploy/copy-db.sh ./
ENV ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_gcServer=0 \
    DOTNET_GCConserveMemory=7 \
    DOTNET_PROCESSOR_COUNT=1 \
    LANG=en_US.UTF-8
USER postgres
EXPOSE 10000
ENTRYPOINT ["bash", "start.sh"]
