namespace PBrowser;

/// <summary>
/// Local Chrome-style new tab page. Kept inline and written into the profile directory so the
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
  * { box-sizing: border-box; }
  body { margin: 0; min-height: 100vh; background: #fff; color: #202124; font-family: "Segoe UI", Arial, sans-serif; display: flex; align-items: center; justify-content: center; }
  .wrap { width: 100%; max-width: 680px; padding: 0 24px 90px; text-align: center; }
  .logo { font-size: 60px; font-weight: 600; letter-spacing: -2px; margin-bottom: 30px; user-select: none; }
  form { position: relative; }
  input { width: 100%; height: 46px; border: 1px solid #dadce0; border-radius: 24px; padding: 0 54px 0 22px; font: 16px "Segoe UI", Arial, sans-serif; outline: none; box-shadow: 0 2px 6px rgba(32,33,36,.10); }
  input:hover, input:focus { box-shadow: 0 4px 12px rgba(32,33,36,.18); }
  .search { position: absolute; right: 8px; top: 6px; width: 34px; height: 34px; border: 0; border-radius: 50%; background: transparent; cursor: pointer; display: flex; align-items: center; justify-content: center; }
  .search:hover { background: #f1f3f4; }
  .shortcuts { display: flex; flex-wrap: wrap; gap: 18px; justify-content: center; margin-top: 40px; }
  a.tile { width: 96px; padding: 12px 4px; border-radius: 12px; text-decoration: none; color: #202124; display: flex; flex-direction: column; align-items: center; gap: 8px; font-size: 12.5px; }
  a.tile:hover { background: #f1f3f4; }
  .circle { width: 48px; height: 48px; border-radius: 50%; display: flex; align-items: center; justify-content: center; color: #fff; font-size: 20px; font-weight: 600; }
  .foot { margin-top: 56px; color: #5f6368; font-size: 12px; }
</style>
</head>
<body>
  <div class="wrap">
    <div class="logo" aria-label="PBrowser">
      <span style="color:#4285F4">P</span><span style="color:#EA4335">B</span><span style="color:#FBBC05">r</span><span style="color:#4285F4">o</span><span style="color:#34A853">w</span><span style="color:#EA4335">s</span><span style="color:#4285F4">e</span><span style="color:#EA4335">r</span>
    </div>
    <form id="f">
      <input id="q" placeholder="Search Google or type a URL" autocomplete="off" autofocus>
      <button class="search" type="submit" aria-label="Search">
        <svg width="18" height="18" viewBox="0 0 24 24" fill="#5f6368"><path d="M15.5 14h-.79l-.28-.27A6.47 6.47 0 0 0 16 9.5 6.5 6.5 0 1 0 9.5 16c1.61 0 3.09-.59 4.23-1.57l.27.28v.79l5 4.99L20.49 19l-4.99-5zm-6 0C7.01 14 5 11.99 5 9.5S7.01 5 9.5 5 14 7.01 14 9.5 11.99 14 9.5 14z"/></svg>
      </button>
    </form>
    <div class="shortcuts">
      <a class="tile" href="https://www.youtube.com/"><span class="circle" style="background:#FF0033">Y</span>YouTube</a>
      <a class="tile" href="https://en.wikipedia.org/"><span class="circle" style="background:#202124">W</span>Wikipedia</a>
      <a class="tile" href="https://github.com/"><span class="circle" style="background:#24292F">G</span>GitHub</a>
      <a class="tile" href="https://www.google.com/"><span class="circle" style="background:#4285F4">G</span>Google</a>
    </div>
    <div class="foot">Portable browser &middot; Chrome-style interface</div>
  </div>
  <script>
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
