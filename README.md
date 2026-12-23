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

### Build-time PDFs

A page can declaratively generate a PDF from a dedicated Razor template:

```yaml
pdf:
  output: amir-hesamian-cv.pdf
  font_family: "DejaVu Serif"
  font_files:
    - ../fonts/DejaVuSerif.ttf
    - ../fonts/DejaVuSerif-Bold.ttf
    - ../fonts/DejaVuSerif-Italic.ttf
    - ../fonts/DejaVuSerif-BoldItalic.ttf
    - ../fonts/DejaVuSans.ttf
```

The page's Razor template is rendered in PDF mode and written beside its generated `index.html`. Font paths are relative to the page's data directory and are registered with the PDF renderer at build time. The CV model also supports `page_break_before: true` on experience entries and roles for intentional page composition.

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

Site-wide settings (navbar links, site name, footer) are in `Data/site.yaml`.
