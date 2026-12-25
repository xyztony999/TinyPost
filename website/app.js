// 复制安装命令：按钮文字切到「已复制」，1.6 秒后复原；不安全上下文回退到 execCommand
(function () {
  function fallbackCopy(text, done) {
    var area = document.createElement('textarea');
    area.value = text;
    area.setAttribute('readonly', '');
    area.style.position = 'fixed';
    area.style.opacity = '0';
    document.body.appendChild(area);
    area.select();
    try { document.execCommand('copy'); done(); } catch (e) { /* 忽略：复制失败不影响页面 */ }
    document.body.removeChild(area);
  }

  document.querySelectorAll('.copy').forEach(function (button) {
    button.addEventListener('click', function () {
      var text = button.getAttribute('data-copy') || '';
      var done = function () {
        button.textContent = '已复制';
        button.classList.add('copied');
        window.setTimeout(function () {
          button.textContent = '复制';
          button.classList.remove('copied');
        }, 1600);
      };
      if (navigator.clipboard && navigator.clipboard.writeText) {
        navigator.clipboard.writeText(text).then(done, function () { fallbackCopy(text, done); });
      } else {
        fallbackCopy(text, done);
      }
    });
  });
})();

// 日志条打印动画的兜底：动画结束（或 3.2 秒后）强制落到终态
window.setTimeout(function () {
  document.querySelectorAll('.wire').forEach(function (wire) { wire.classList.add('is-done'); });
}, 3200);
