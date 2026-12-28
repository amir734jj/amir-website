FROM mcr.microsoft.com/dotnet/sdk:11.0-alpine AS source
WORKDIR /src
COPY . .

FROM source AS build
RUN dotnet restore RazorBlogGenerator/RazorBlogGenerator.csproj
RUN dotnet publish RazorBlogGenerator/RazorBlogGenerator.csproj -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:11.0-alpine AS generate
WORKDIR /app
COPY --from=build /app .
RUN apk add --no-cache font-dejavu

RUN dotnet RazorBlogGenerator.dll validate
RUN dotnet RazorBlogGenerator.dll build -o /site

FROM source AS build-server
RUN apk add --no-cache clang build-base zlib-dev
RUN dotnet publish RazorBlogGenerator/RazorBlogGenerator.csproj -c Release -p:PublishAot=true -o /server

FROM mcr.microsoft.com/dotnet/runtime-deps:11.0-alpine
WORKDIR /app
COPY --from=build-server /server/RazorBlogGenerator .
COPY --from=generate /site /app/dist
ENV PORT=80
ENV DOTNET_gcServer=0
HEALTHCHECK --interval=30s --timeout=3s --start-period=5s --retries=3 \
	CMD wget --no-verbose --tries=1 --spider "http://127.0.0.1:${PORT}/health" || exit 1
ENTRYPOINT ["./RazorBlogGenerator", "serve", "-o", "/app/dist"]
