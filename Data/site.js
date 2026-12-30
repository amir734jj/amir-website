(function () {
  'use strict';

  var root = document.documentElement;
  var themeToggle = document.getElementById('theme-toggle');
  var hljsLight = document.getElementById('hljs-light');
  var hljsDark = document.getElementById('hljs-dark');
  var themeColor = document.querySelector('meta[name="theme-color"]');

  function applyTheme(theme, persist) {
    root.setAttribute('data-bs-theme', theme);

    if (hljsLight && hljsDark) {
      hljsLight.disabled = theme === 'dark';
      hljsDark.disabled = theme !== 'dark';
    }

    if (themeColor) {
      themeColor.setAttribute('content', theme === 'dark' ? '#212529' : '#ffffff');
    }

    if (themeToggle) {
      var icon = themeToggle.querySelector('i');
      if (icon) {
        icon.className = theme === 'dark' ? 'bi bi-sun' : 'bi bi-moon-stars';
      }
      themeToggle.setAttribute('aria-pressed', theme === 'dark' ? 'true' : 'false');
    }

    if (persist) {
      try {
        localStorage.setItem('theme', theme);
      } catch (e) { }
    }
  }

  applyTheme(root.getAttribute('data-bs-theme') || 'light', false);

  if (themeToggle) {
    themeToggle.addEventListener('click', function () {
      applyTheme(root.getAttribute('data-bs-theme') === 'dark' ? 'light' : 'dark', true);
    });
  }

  if (window.hljs) {
    window.hljs.highlightAll();
  }

  // Copy buttons on code blocks
  function copyText(text, done) {
    if (navigator.clipboard && navigator.clipboard.writeText) {
      navigator.clipboard.writeText(text).then(done, function () { fallbackCopy(text); done(); });
    } else {
      fallbackCopy(text);
      done();
    }
  }

  function fallbackCopy(text) {
    var area = document.createElement('textarea');
    area.value = text;
    area.setAttribute('readonly', '');
    area.style.position = 'fixed';
    area.style.opacity = '0';
    document.body.appendChild(area);
    area.select();
    try { document.execCommand('copy'); } catch (e) { }
    document.body.removeChild(area);
  }

  var codeBlocks = document.querySelectorAll('.post-content pre');
  Array.prototype.forEach.call(codeBlocks, function (pre) {
    var code = pre.querySelector('code');
    if (!code) {
      return;
    }

    var button = document.createElement('button');
    button.type = 'button';
    button.className = 'btn btn-sm btn-outline-secondary code-copy';
    button.textContent = 'Copy';
    button.setAttribute('aria-label', 'Copy code');
    button.addEventListener('click', function () {
      copyText(code.innerText, function () {
        button.textContent = 'Copied!';
        window.setTimeout(function () { button.textContent = 'Copy'; }, 1500);
      });
    });
    pre.appendChild(button);
  });

  // Table of contents
  var postContent = document.querySelector('.post-content');
  if (postContent) {
    var headings = Array.prototype.slice.call(postContent.querySelectorAll('h2, h3'));

    headings.forEach(function (heading, index) {
      if (!heading.id) {
        var slug = (heading.textContent || '').trim().toLowerCase()
          .replace(/[^a-z0-9\s-]/g, '')
          .replace(/\s+/g, '-')
          .replace(/-+/g, '-')
          .replace(/^-|-$/g, '');
        heading.id = slug || ('section-' + index);
      }
    });

    var toc = document.getElementById('post-toc');
    var tocList = document.getElementById('toc-list');
    if (toc && tocList && headings.length >= 3) {
      var tocLinks = [];
      headings.forEach(function (heading) {
        var item = document.createElement('li');
        if (heading.tagName === 'H3') {
          item.className = 'ms-3';
        }
        var link = document.createElement('a');
        link.href = '#' + heading.id;
        link.textContent = heading.textContent;
        link.className = 'text-decoration-none';
        item.appendChild(link);
        tocList.appendChild(item);
        tocLinks.push(link);
      });

      toc.hidden = false;

      if ('IntersectionObserver' in window) {
        var visible = {};
        var observer = new IntersectionObserver(function (entries) {
          entries.forEach(function (entry) {
            visible[entry.target.id] = entry.isIntersecting;
          });

          var activeId = null;
          headings.forEach(function (heading) {
            if (!activeId && visible[heading.id]) {
              activeId = heading.id;
            }
          });

          if (!activeId) {
            for (var i = headings.length - 1; i >= 0; i--) {
              if (headings[i].getBoundingClientRect().top < 140) {
                activeId = headings[i].id;
                break;
              }
            }
          }

          tocLinks.forEach(function (link) {
            link.classList.toggle('fw-semibold', activeId !== null && link.getAttribute('href') === '#' + activeId);
          });
        }, { rootMargin: '-90px 0px -70% 0px', threshold: 0 });

        headings.forEach(function (heading) { observer.observe(heading); });
      }
    }
  }

  // Tag filtering on post lists
  var filterButtons = Array.prototype.slice.call(document.querySelectorAll('[data-tag-filter]'));
  if (filterButtons.length) {
    var cards = Array.prototype.slice.call(document.querySelectorAll('[data-post-tags]'));
    var emptyMessage = document.getElementById('post-filter-empty');

    var applyFilter = function (tag) {
      tag = (tag || 'all').toLowerCase();
      var found = false;

      cards.forEach(function (card) {
        var tags = (card.getAttribute('data-post-tags') || '').toLowerCase().split('|');
        var show = tag === 'all' || tags.indexOf(tag) !== -1;
        card.hidden = !show;
        if (show) {
          found = true;
        }
      });

      if (emptyMessage) {
        emptyMessage.hidden = found;
      }

      filterButtons.forEach(function (button) {
        var active = (button.getAttribute('data-tag-filter') || 'all').toLowerCase() === tag;
        button.classList.toggle('active', active);
        button.setAttribute('aria-pressed', active ? 'true' : 'false');
      });
    };

    filterButtons.forEach(function (button) {
      button.addEventListener('click', function () {
        var tag = button.getAttribute('data-tag-filter') || 'all';
        applyFilter(tag);

        var url = new URL(window.location.href);
        if (tag === 'all') {
          url.searchParams.delete('tag');
        } else {
          url.searchParams.set('tag', tag);
        }
        window.history.replaceState(null, '', url);
      });
    });

    applyFilter(new URLSearchParams(window.location.search).get('tag') || 'all');
  }

  // Reading progress bar on posts
  var progressBar = document.getElementById('reading-progress-bar');
  if (progressBar && postContent) {
    var updateProgress = function () {
      var rect = postContent.getBoundingClientRect();
      var viewport = window.innerHeight;
      var total = rect.height - viewport + 180;
      var scrolled = Math.min(Math.max(-rect.top + 120, 0), Math.max(total, 1));
      progressBar.style.transform = 'scaleX(' + (total > 0 ? scrolled / total : 1) + ')';
    };

    window.addEventListener('scroll', updateProgress, { passive: true });
    window.addEventListener('resize', updateProgress);
    updateProgress();
  }

  // Back to top button
  var backToTop = document.getElementById('back-to-top');
  if (backToTop) {
    window.addEventListener('scroll', function () {
      backToTop.classList.toggle('show', window.scrollY > 600);
    }, { passive: true });

    backToTop.addEventListener('click', function () {
      window.scrollTo({ top: 0, behavior: 'smooth' });
    });
  }
})();
