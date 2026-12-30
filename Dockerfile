FROM mcr.microsoft.com/dotnet/sdk:11.0-alpine AS build
WORKDIR /src
RUN apk add --no-cache clang build-base zlib-dev font-dejavu
COPY RazorBlogGenerator/RazorBlogGenerator.csproj ./RazorBlogGenerator/
RUN dotnet restore RazorBlogGenerator/RazorBlogGenerator.csproj
COPY . .
RUN dotnet run --project RazorBlogGenerator/RazorBlogGenerator.csproj -c Release --no-launch-profile --no-restore -- validate
RUN dotnet run --project RazorBlogGenerator/RazorBlogGenerator.csproj -c Release --no-launch-profile --no-build -- build -o /site

FROM alpine:latest
RUN apk add --no-cache darkhttpd
WORKDIR /app
COPY --from=build /site /app/dist
ENV PORT=80
EXPOSE 80
HEALTHCHECK --interval=30s --timeout=3s --start-period=5s --retries=3 \
	CMD wget -q --spider "http://127.0.0.1:${PORT}/" || exit 1
ENTRYPOINT ["sh", "-c", "exec darkhttpd /app/dist --port \"${PORT:-80}\" --no-listing"]
