FROM mcr.microsoft.com/dotnet/sdk:11.0-alpine AS build
WORKDIR /src
RUN apk add --no-cache clang build-base zlib-dev font-dejavu
COPY RazorBlogGenerator/RazorBlogGenerator.csproj ./RazorBlogGenerator/
RUN dotnet restore RazorBlogGenerator/RazorBlogGenerator.csproj
COPY . .
RUN dotnet run --project RazorBlogGenerator/RazorBlogGenerator.csproj -c Release --no-launch-profile --no-restore -- validate
RUN dotnet run --project RazorBlogGenerator/RazorBlogGenerator.csproj -c Release --no-launch-profile --no-build -- build -o /site
RUN dotnet publish RazorBlogGenerator/RazorBlogGenerator.csproj -c Release -p:PublishAot=true -o /server

FROM mcr.microsoft.com/dotnet/runtime-deps:11.0-alpine
WORKDIR /app
COPY --from=build /server/RazorBlogGenerator .
COPY --from=build /site /app/dist
ENV PORT=80
ENV DOTNET_gcServer=0
HEALTHCHECK --interval=30s --timeout=3s --start-period=5s --retries=3 \
	CMD wget --no-verbose --tries=1 --spider "http://127.0.0.1:${PORT}/health" || exit 1
ENTRYPOINT ["./RazorBlogGenerator", "serve", "-o", "/app/dist"]
