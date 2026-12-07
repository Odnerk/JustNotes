FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY . .
RUN dotnet restore "JustNotes.csproj"
RUN dotnet publish "JustNotes.csproj" -c Release -o /app/publish --no-restore
RUN if [ ! -f /app/publish/wwwroot/_framework/blazor.web.js ]; then \
      mkdir -p /app/publish/wwwroot/_framework && \
      BLAZOR_JS=$(find /usr/share/dotnet -name "blazor.web.js" | head -n 1) && \
      if [ -n "$BLAZOR_JS" ]; then cp "$BLAZOR_JS" /app/publish/wwwroot/_framework/blazor.web.js; fi; \
    fi

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

COPY --from=build /app/publish .

ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080

ENTRYPOINT ["sh", "-c", "ASPNETCORE_URLS=http://+:${PORT:-8080} dotnet JustNotes.dll"]
