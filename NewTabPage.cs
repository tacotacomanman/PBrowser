namespace PBrowser;

/// <summary>
/// Local Taco Browser new tab page. Kept inline and written into the profile directory so the
/// page works offline and does not depend on any external resource.
/// </summary>
internal static class NewTabPage
{
    public const string Html = """
<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>New Tab</title>
<style>
  :root { color-scheme: light; }
  * { box-sizing: border-box; }
  html, body { min-height: 100%; }
  body {
    margin: 0; min-height: 100vh; color: #202124;
    font-family: "Segoe UI", system-ui, Arial, sans-serif;
    background:
      radial-gradient(circle at 12% 8%, #fff0dc 0, transparent 36%),
      radial-gradient(circle at 88% 18%, #ffe6df 0, transparent 34%),
      linear-gradient(180deg, #fffaf5 0%, #fffdfb 100%);
    display: flex; flex-direction: column;
  }
  .top { display: flex; justify-content: space-between; align-items: center; padding: 18px 26px; font-size: 13px; }
  .brand-mini { display: flex; align-items: center; gap: 9px; font-weight: 650; color: #3b312b; letter-spacing: .01em; }
  .dot { width: 10px; height: 10px; border-radius: 50%; background: linear-gradient(135deg, #ffb347, #e85d1a); box-shadow: 0 0 0 4px rgba(232,93,26,.12); }
  .pill { padding: 6px 12px; border-radius: 999px; background: rgba(255,255,255,.72); border: 1px solid rgba(226,205,188,.65); color: #7a5b45; font-size: 12px; }
  main { flex: 1; display: flex; align-items: center; justify-content: center; padding: 18px 24px 64px; }
  .wrap { width: 100%; max-width: 700px; text-align: center; margin-top: -30px; }
  .mark {
    width: 72px; height: 72px; margin: 0 auto 14px; border-radius: 22px;
    background: linear-gradient(135deg, #ffb74d, #e85d1a);
    display: flex; align-items: center; justify-content: center;
    color: #fff; font-size: 40px; font-weight: 800; line-height: 1;
    box-shadow: 0 12px 28px rgba(232,93,26,.24), inset 0 1px 0 rgba(255,255,255,.35);
    user-select: none;
  }
  .word { font-size: 56px; font-weight: 800; letter-spacing: -2.8px; line-height: 1; color: #2a211c; user-select: none; }
  .word span { color: #e85d1a; }
  .tag { margin-top: 12px; color: #8a7a70; font-size: 15px; }
  form { position: relative; margin: 30px auto 0; max-width: 620px; }
  input {
    width: 100%; height: 54px; border: 1px solid #ead9cb; border-radius: 27px;
    padding: 0 62px 0 24px; font: 17px "Segoe UI", system-ui, Arial, sans-serif;
    color: #202124; background: rgba(255,255,255,.94); outline: none;
    box-shadow: 0 8px 24px rgba(120,80,50,.10);
    transition: box-shadow .18s ease, border-color .18s ease;
  }
  input:hover { box-shadow: 0 10px 28px rgba(120,80,50,.14); }
  input:focus { border-color: #f08a4b; box-shadow: 0 0 0 4px rgba(232,93,26,.13), 0 10px 28px rgba(120,80,50,.14); }
  input::placeholder { color: #9a8b82; }
  .search {
    position: absolute; right: 9px; top: 9px; width: 36px; height: 36px;
    border: 0; border-radius: 50%; background: #fff3e8; color: #d0560f;
    cursor: pointer; display: flex; align-items: center; justify-content: center;
    transition: background .15s ease, transform .15s ease;
  }
  .search:hover { background: #ffe4cf; transform: scale(1.05); }
  .shortcuts { display: grid; grid-template-columns: repeat(6, minmax(0, 1fr)); gap: 10px; margin: 28px auto 0; max-width: 620px; }
  a.tile {
    display: flex; flex-direction: column; align-items: center; gap: 8px;
    padding: 12px 4px; border-radius: 16px; text-decoration: none;
    color: #3d332d; font-size: 12.5px; font-weight: 500;
    transition: background .15s ease, transform .15s ease, box-shadow .15s ease;
  }
  a.tile:hover { background: rgba(255,255,255,.8); transform: translateY(-2px); box-shadow: 0 6px 18px rgba(120,80,50,.08); }
  .circle {
    width: 46px; height: 46px; border-radius: 50%;
    display: flex; align-items: center; justify-content: center;
    color: #fff; font-size: 18px; font-weight: 700;
    box-shadow: 0 3px 9px rgba(0,0,0,.12);
  }
  .foot { margin-top: 46px; display: flex; flex-wrap: wrap; gap: 8px 10px; justify-content: center; color: #8d7d73; font-size: 12px; }
  .hint { padding: 5px 10px; border-radius: 9px; background: rgba(255,255,255,.68); border: 1px solid rgba(232,217,203,.72); }
  .hint b { color: #6e5a4e; font-weight: 600; }
  @media (max-width: 640px) {
    .shortcuts { grid-template-columns: repeat(3, minmax(0, 1fr)); }
    .word { font-size: 46px; }
    .top { padding: 14px 18px; }
  }
</style>
</head>
<body>
  <div class="top">
    <div class="brand-mini"><span class="dot"></span>Taco Browser</div>
    <div class="pill" id="greet">Hello</div>
  </div>
  <main>
    <div class="wrap">
      <div class="mark" aria-hidden="true">T</div>
      <div class="word">Taco<span>.</span></div>
      <div class="tag">A calmer corner of the web.</div>
      <form id="f">
        <input id="q" placeholder="Search Google or type a URL" autocomplete="off" autofocus aria-label="Search">
        <button class="search" type="submit" aria-label="Search">
          <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round"><circle cx="11" cy="11" r="6.5"/><path d="M16 16l4.2 4.2"/></svg>
        </button>
      </form>
      <div class="shortcuts">
        <a class="tile" href="https://www.youtube.com/"><span class="circle" style="background:#FF0033">Y</span>YouTube</a>
        <a class="tile" href="https://en.wikipedia.org/"><span class="circle" style="background:#202124">W</span>Wikipedia</a>
        <a class="tile" href="https://github.com/"><span class="circle" style="background:#24292F">G</span>GitHub</a>
        <a class="tile" href="https://mail.google.com/"><span class="circle" style="background:#EA4335">M</span>Gmail</a>
        <a class="tile" href="https://www.reddit.com/"><span class="circle" style="background:#FF4500">R</span>Reddit</a>
        <a class="tile" href="https://www.google.com/"><span class="circle" style="background:#4285F4">G</span>Google</a>
      </div>
      <div class="foot">
        <span class="hint"><b>Ctrl+T</b> New tab</span>
        <span class="hint"><b>Ctrl+Shift+N</b> Network &amp; trust</span>
        <span class="hint">Built for Taco</span>
      </div>
    </div>
  </main>
  <script>
    (function () {
      var h = new Date().getHours();
      var greet = h < 5 ? 'Still up?' : h < 12 ? 'Good morning' : h < 18 ? 'Good afternoon' : 'Good evening';
      document.getElementById('greet').textContent = greet;
    })();
    document.getElementById('f').addEventListener('submit', function (e) {
      e.preventDefault();
      var v = document.getElementById('q').value.trim();
      if (!v) return;
      if (/^[a-z][a-z0-9+.-]*:\/\//i.test(v)) { location.href = v; return; }
      if (!/\s/.test(v) && (v.indexOf('.') >= 0 || v === 'localhost')) { location.href = 'https://' + v; return; }
      location.href = 'https://www.google.com/search?q=' + encodeURIComponent(v);
    });
  </script>
</body>
</html>
""";
}
