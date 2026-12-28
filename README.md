# Amir Hesamian – Personal Website

A C# Razor-based static site generator. Content is authored in YAML files with typed C# models, rendered through Razor templates, and output as static HTML.

## Run locally

```bash
cd RazorBlogGenerator
dotnet run -- build
```

Output is written to `RazorBlogGenerator/dist/`.

You can also specify a custom output path:

```bash
dotnet run -- build -o /path/to/output
```

### Other commands

```bash
dotnet run -- watch              # Watch for changes, rebuild, and serve at http://localhost:8080
dotnet run -- watch -p 3000      # Custom port
dotnet run -- schema             # Generate JSON schemas from C# models
dotnet run -- validate           # Validate YAML files against schemas
dotnet run -- --help             # Show all commands
```

## Run with Docker

```bash
docker build -t amir-website .
docker run -p 8080:80 amir-website
```

Site is served at `http://localhost:8080`. The Docker build validates YAML, generates static HTML, and serves it with nginx.

## Adding content

### Blog post

Create a folder in `Data/posts/` with `index.yaml` and `content.md`:

**`Data/posts/my-new-post/index.yaml`**
```yaml
# $schema: ../../../Schemas/post-model.schema.json
model: PostModel
template: Post.cshtml
title: "My New Post"
published_on: "2026-05-01"
excerpt: "A short summary."
tags:
  - example
```

**`Data/posts/my-new-post/content.md`**
```markdown
# My New Post

Content goes here. Images can be co-located:

![Diagram](diagram.png)
```

### Folder routing

Routes are derived from the folder structure — no `slug` field needed:
- `Data/index.yaml` → `/`
- `Data/cv/index.yaml` → `/cv/`
- `Data/posts/my-post/index.yaml` → `/posts/my-post/`

Assets (images, etc.) placed alongside content are copied to the same route in the output.
During generation, JPEG images are compressed at quality 85 and PNG images are compressed losslessly.
Originals are used if optimization would make a file larger; animated images are copied unchanged.
Image URLs and source files remain unchanged.

A shared 1200×630 Open Graph image is generated from the site name, footer, and CV tagline.
Pages with a custom `og_image` and the CV profile image keep their own social previews.

The production server caches generated files, including HTML and PDFs, for 24 hours. Updates may
therefore take up to 24 hours to appear for returning visitors. The development watch server disables caching.

### Build-time PDFs

A page can declaratively generate a PDF from a dedicated Razor template:

```yaml
pdf:
  output: amir-hesamian-cv.pdf
  font_family: "DejaVu Serif"
  font_files:
    - ../fonts/DejaVu/DejaVuSerif.ttf
    - ../fonts/DejaVu/DejaVuSerif-Bold.ttf
    - ../fonts/DejaVu/DejaVuSerif-Italic.ttf
    - ../fonts/DejaVu/DejaVuSerif-BoldItalic.ttf
    - ../fonts/DejaVu/DejaVuSans.ttf
```

The page's Razor template is rendered in PDF mode and written beside its generated `index.html`. Font paths are relative to the page's data directory and may refer to files in that directory or the shared `Data/fonts` directory. They are registered with the PDF renderer at build time. The CV model also supports `page_break_before: true` on experience entries and roles for intentional page composition.

CV experience bullets and activities support Markdown links such as `[Example](https://example.com)`; raw HTML is disabled.
Each CV experience entry must set `status` to `Current` or `Former`; this identifies the current employer in profile metadata.
The CV contact's `address` is optional. When provided, it contains `house_number`, `road`, `city`, `state`, `postcode`, and a required two-letter `country_code`; it is formatted using that country's address conventions.
The CV contact's phone is optional. For a local-format phone number, set `phone_region` to its two-letter region code; international numbers can include their country code instead.

### Page variables

Any `index.yaml` can declare a `vars` map. References to `{{key}}` in the corresponding `content.md` are resolved to their values at build time by a custom Markdig inline parser.

**`Data/posts/my-post/index.yaml`**
```yaml
model: PostModel
template: Post.cshtml
title: "My Post"
published_on: "2026-05-01"
excerpt: "..."
vars:
  phone_number: "+18559280098"
  support_email: "help@example.com"
```

**`Data/posts/my-post/content.md`**
```markdown
Text **START** to {{phone_number}} to opt in, or email {{support_email}}.
```

If a key is referenced but not defined, the original `{{key}}` literal is preserved in the output.

### New page type

1. Create a C# class extending `ContentPage` with `[SchemaName]`
2. Create a `.cshtml` template
3. Add a folder with `index.yaml` in `Data/`
4. Run `dotnet run -- schema` to regenerate schemas

Site-wide settings (navbar links, site name, canonical site URL, and footer) are in `Data/site.yaml`. The CV's `description` supplies its search and social metadata. `Data/robots.txt` is copied to the site root.
