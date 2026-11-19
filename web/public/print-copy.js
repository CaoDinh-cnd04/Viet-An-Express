/*
 * Trang in bill A4 / nhãn A6 (backend OrderDocumentRenderer, ghi vào tab /print của portal): nút copy ảnh theo trang và theo liên.
 * File tĩnh cùng tên miền portal → chạy được với CSP script-src 'self', không phải thêm mã băm.
 * Cách chụp: chép phần tử + CSS của trang vào SVG <foreignObject> → vẽ lên canvas → PNG (ảnh / mã vạch đều nhúng sẵn data:, không tải ngoài).
 * Trình duyệt cho ghi clipboard (https / localhost) → copy luôn; không cho (http) → hiện ảnh để chuột phải "Sao chép hình ảnh" hoặc tải PNG.
 */
(function () {
  'use strict';
  var SCALE = 2;
  /** Lề trắng quanh ảnh (px) — dán vào Zalo / email không bị sát viền. */
  var PAD = 12;
  var doc = document;

  var style = doc.createElement('style');
  style.textContent =
    '.cp-bar{display:flex;justify-content:flex-end;gap:6px;margin:10px auto -6px;font:12px system-ui,sans-serif}' +
    '.cp-bar button{padding:4px 12px;border:1px solid #1e6b2c;border-radius:6px;background:#fff;color:#1e6b2c;font-weight:600;cursor:pointer}' +
    '.cp-bar button:disabled{opacity:.6;cursor:wait}' +
    '.cp-toast{position:fixed;left:50%;bottom:24px;transform:translateX(-50%);padding:8px 16px;border-radius:6px;background:#1e6b2c;color:#fff;font:13px system-ui,sans-serif;z-index:20}' +
    '.cp-modal{position:fixed;inset:0;display:flex;flex-direction:column;align-items:center;justify-content:center;gap:10px;padding:16px;background:rgba(0,0,0,.6);z-index:30;font:13px system-ui,sans-serif;color:#fff}' +
    '.cp-modal img{max-width:92vw;max-height:78vh;background:#fff;box-shadow:0 2px 12px rgba(0,0,0,.4)}' +
    '.cp-modal .cp-actions{display:flex;gap:8px}' +
    '.cp-modal a,.cp-modal button{padding:6px 14px;border:0;border-radius:6px;background:#fff;color:#1e6b2c;font-weight:600;text-decoration:none;cursor:pointer}' +
    '@media print{.cp-bar,.cp-toast,.cp-modal{display:none!important}}';
  doc.head.appendChild(style);

  /** CSS của trang, đổi "body" thành khung bọc để body.a4 / body.no-sender… vẫn áp vào bản chụp. */
  function pageCss() {
    var css = '';
    doc.querySelectorAll('style').forEach(function (s) { if (s !== style) css += s.textContent + '\n'; });
    return css.replace(/(^|[\s,}])body(?=[\s.{:,#[>])/g, '$1.cp-root');
  }

  function toast(text) {
    var t = doc.createElement('div');
    t.className = 'cp-toast';
    t.textContent = text;
    doc.body.appendChild(t);
    setTimeout(function () { t.remove(); }, 2600);
  }

  function fileName(label) {
    var bills = (doc.title.split(' - ').pop() || 'bill').replace(/[^\w,+-]+/g, '_');
    return 'VietAn-' + bills + '-' + label.replace(/\s+/g, '-') + '.png';
  }

  /** Phần tử → Promise<Blob PNG>. */
  function render(el) {
    var rect = el.getBoundingClientRect();
    var w = Math.ceil(rect.width) + PAD * 2, h = Math.ceil(rect.height) + PAD * 2;
    var clone = el.cloneNode(true);
    clone.style.margin = '0';
    clone.style.boxShadow = 'none';
    var root = doc.createElement('div');
    root.className = 'cp-root ' + doc.body.className;
    root.style.cssText = 'box-sizing:border-box;margin:0;padding:' + PAD + 'px;background:#fff;width:' + w + 'px;height:' + h + 'px;overflow:hidden';
    var css = doc.createElement('style');
    css.textContent = pageCss();
    root.appendChild(css);
    // CSS gói trong khung: trang in theo từng đơn gói CSS bill / invoice / CVCK trong .d-bill / .d-inv / .d-cvck ("div.d-bill .slip …"),
    // shipping mark in kèm bill gói trong .bill-marks. Bản sao tách khỏi khung thì mất hết CSS (17/11/2026: ảnh liên 1 của trang gộp
    // ra mã vạch / QR to tướng) → bọc lại đúng các khung đó (giữ class, vd no-sender), từ ngoài vào trong.
    var inner = root;
    var scopes = [];
    for (var a = el.parentElement; a && a !== doc.body; a = a.parentElement) {
      if (a.matches('.d-bill, .d-inv, .d-cvck, .bill-marks')) scopes.unshift(a);
    }
    scopes.forEach(function (s) {
      var frame = s.cloneNode(false);
      frame.removeAttribute('id');
      // height 100%: liên (.slip height 100%) lấp đủ khung ảnh như khi nằm thẳng trong root.
      frame.style.cssText = 'width:auto;height:100%;margin:0;padding:0;background:#fff';
      inner.appendChild(frame);
      inner = frame;
    });
    inner.appendChild(clone);
    root.setAttribute('xmlns', 'http://www.w3.org/1999/xhtml');
    var xhtml = new XMLSerializer().serializeToString(root);
    var svg = '<svg xmlns="http://www.w3.org/2000/svg" width="' + w * SCALE + '" height="' + h * SCALE + '" viewBox="0 0 ' + w + ' ' + h + '">' +
      '<foreignObject x="0" y="0" width="' + w + '" height="' + h + '">' + xhtml + '</foreignObject></svg>';
    return new Promise(function (resolve, reject) {
      var img = new Image();
      img.onload = function () {
        var canvas = doc.createElement('canvas');
        canvas.width = w * SCALE;
        canvas.height = h * SCALE;
        var ctx = canvas.getContext('2d');
        ctx.fillStyle = '#fff';
        ctx.fillRect(0, 0, canvas.width, canvas.height);
        ctx.drawImage(img, 0, 0, canvas.width, canvas.height);
        canvas.toBlob(function (blob) { blob ? resolve(blob) : reject(new Error('toBlob')); }, 'image/png');
      };
      img.onerror = function () { reject(new Error('svg')); };
      img.src = 'data:image/svg+xml;charset=utf-8,' + encodeURIComponent(svg);
    });
  }

  /** Không ghi được clipboard: hiện ảnh để chuột phải sao chép, kèm nút tải PNG. */
  function showImage(blob, label) {
    var url = URL.createObjectURL(blob);
    var modal = doc.createElement('div');
    modal.className = 'cp-modal';
    modal.innerHTML = '<div>Chuột phải vào ảnh → <b>Sao chép hình ảnh</b> (Copy image), hoặc tải file PNG.</div>' +
      '<img alt=""><div class="cp-actions"><a>Tải PNG</a><button type="button">Đóng</button></div>';
    modal.querySelector('img').src = url;
    var a = modal.querySelector('a');
    a.href = url;
    a.download = fileName(label);
    var close = function () { modal.remove(); URL.revokeObjectURL(url); };
    modal.querySelector('button').addEventListener('click', close);
    modal.addEventListener('click', function (e) { if (e.target === modal) close(); });
    doc.body.appendChild(modal);
  }

  function copy(el, label, button) {
    button.disabled = true;
    var done = function () { button.disabled = false; };
    var png = render(el);
    var canClipboard = window.isSecureContext && navigator.clipboard && navigator.clipboard.write && window.ClipboardItem;
    if (canClipboard) {
      // Truyền Promise vào ClipboardItem để giữ "thao tác của người dùng" trong lúc vẽ ảnh (Chrome / Safari).
      navigator.clipboard.write([new ClipboardItem({ 'image/png': png })])
        .then(function () { toast('Đã copy ảnh ' + label + ' — dán (Ctrl+V) vào Zalo, email, Word…'); })
        .catch(function () { return png.then(function (b) { showImage(b, label); }); })
        .catch(function () { toast('Không tạo được ảnh — hãy dùng nút In → Lưu thành PDF'); })
        .then(done);
    } else {
      png.then(function (b) { showImage(b, label); })
        .catch(function () { toast('Không tạo được ảnh — hãy dùng nút In → Lưu thành PDF'); })
        .then(done);
    }
  }

  function button(text, target, label) {
    var b = doc.createElement('button');
    b.type = 'button';
    b.textContent = text;
    b.addEventListener('click', function () { copy(target, label, b); });
    return b;
  }

  /**
   * Logo khách thường có sẵn viền trắng trong file (vd 27% bên trái) nên căn góc vẫn trông như ở giữa: cắt viền trắng / trong suốt.
   * Không đọc được ảnh thì giữ nguyên ảnh gốc.
   */
  var TRIM_MIN = 245, TRIM_ALPHA = 16;
  var trimmed = {};
  function trimMargins(source) {
    var c = doc.createElement('canvas');
    c.width = source.naturalWidth;
    c.height = source.naturalHeight;
    if (!c.width || !c.height) return null;
    var ctx = c.getContext('2d');
    ctx.drawImage(source, 0, 0);
    var data = ctx.getImageData(0, 0, c.width, c.height).data;
    var left = c.width, right = -1, top = c.height, bottom = -1;
    for (var y = 0; y < c.height; y++) {
      for (var x = 0; x < c.width; x++) {
        var i = (y * c.width + x) * 4;
        if (data[i + 3] <= TRIM_ALPHA || (data[i] >= TRIM_MIN && data[i + 1] >= TRIM_MIN && data[i + 2] >= TRIM_MIN)) continue;
        if (x < left) left = x;
        if (x > right) right = x;
        if (y < top) top = y;
        if (y > bottom) bottom = y;
      }
    }
    if (right < 0) return null;
    var w = right - left + 1, h = bottom - top + 1;
    if (w === c.width && h === c.height) return null;
    var out = doc.createElement('canvas');
    out.width = w;
    out.height = h;
    out.getContext('2d').drawImage(c, left, top, w, h, 0, 0, w, h);
    return out.toDataURL('image/png');
  }
  doc.querySelectorAll('img.logo-custom').forEach(function (img) {
    var apply = function () {
      try {
        var src = img.getAttribute('src');
        if (!(src in trimmed)) trimmed[src] = trimMargins(img);
        if (trimmed[src]) img.src = trimmed[src];
      } catch (e) { /* giữ ảnh gốc */ }
    };
    if (img.complete) apply();
    else img.addEventListener('load', apply, { once: true });
  });

  var LIEN = ['Liên 1 (người gửi lưu)', 'Liên 2 (bưu cục gốc)', 'Liên 3 (bưu cục phát)'];
  var slipNo = 0;
  // Shipping mark in kèm bill A4: mỗi tờ .mark-sheet có 2 nhãn cạnh nhau — 1 thanh nút trên tờ (copy cả tờ + từng nhãn);
  // chèn thanh vào giữa 2 nhãn sẽ làm vỡ tờ.
  var pageNo = 0;
  doc.querySelectorAll('section.page, .mark-sheet').forEach(function (page) {
    if (page.closest('.mark-sheet') && page.classList.contains('page')) return;
    var i = pageNo++;
    var bar = doc.createElement('div');
    bar.className = 'cp-bar';
    bar.style.width = page.offsetWidth + 'px';
    var n = i + 1;
    bar.appendChild(button('Copy ảnh trang ' + n, page, 'trang ' + n));
    // Bill A4: mỗi tờ có 1–2 liên (.slip) — copy riêng từng liên.
    if (page.classList.contains('sheet')) {
      page.querySelectorAll(':scope > .slip').forEach(function (slip) {
        // Số liên ghi ở data-slip (bill bỏ liên 1 chỉ có liên 2-3, 11/11/2026); bản cũ không có thì đếm lần lượt.
        var no = +slip.getAttribute('data-slip');
        var name = no ? LIEN[no - 1] : LIEN[slipNo % 3];
        slipNo++;
        bar.appendChild(button('Copy ' + name.split(' (')[0].toLowerCase(), slip, name));
      });
    }
    if (page.classList.contains('mark-sheet')) {
      page.querySelectorAll('section.page').forEach(function (mark) {
        var label = mark.querySelector('.awb-no');
        var name = 'nhãn ' + (label ? label.textContent.replace(/\s+/g, '') : '');
        bar.appendChild(button('Copy ' + name, mark, name));
      });
    }
    page.parentNode.insertBefore(bar, page);
  });
})();
