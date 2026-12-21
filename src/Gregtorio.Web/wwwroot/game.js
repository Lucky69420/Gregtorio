"use strict";
window.startGame = (game, hz, units) => {
  const call = (name, ...args) => game.invokeMethod(name, ...args);
  const el = id => document.getElementById(id);
  const canvas = document.querySelector("canvas");
  const ctx = canvas.getContext("2d");
  const keys = new Set();
  const slot = "gregtorio.foundation.v1";
  let size = 40, rotated = false, pointer, dirty = true, region, lastRegion;
  let cameraX = 0, cameraY = 0;
  let player = call("Advance", 0, 0, 0);
  const report = text => el("result").textContent = text;

  function resize() {
    canvas.width = innerWidth;
    canvas.height = innerHeight;
    dirty = true;
  }
  resize();
  addEventListener("resize", resize);
  addEventListener("blur", () => keys.clear());
  addEventListener("keyup", e => keys.delete(e.code));
  addEventListener("keydown", e => {
    if (e.ctrlKey || e.metaKey || e.altKey || e.repeat) return;
    if (e.code === "KeyR") el("rotate").click();
    keys.add(e.code);
  });
  el("rotate").onclick = () => { rotated = !rotated; dirty = true; };
  el("save").onclick = () => {
    try {
      const previous = localStorage.getItem(slot);
      if (previous !== null) {
        call("Validate", previous);
        localStorage.setItem(slot + ".bak", previous);
      }
      localStorage.setItem(slot, call("Save"));
      report("Saved in this browser");
    } catch { report("Save failed · Check storage or existing save"); }
  };
  el("load").onclick = () => {
    try {
      const json = localStorage.getItem(slot);
      if (json === null) return report("No local save");
      call("Load", json);
      player = call("Advance", 0, 0, 0);
      lastRegion = null;
      dirty = true;
      report("Loaded");
    } catch { report("Cannot read this save"); }
  };
  const tile = e => [Math.floor((e.clientX - cameraX) / size), Math.floor((e.clientY - cameraY) / size)];
  canvas.onmousemove = e => { pointer = e; dirty = true; };
  canvas.onmouseleave = () => { pointer = null; dirty = true; };
  canvas.oncontextmenu = e => e.preventDefault();
  canvas.onmousedown = e => {
    if (e.button === 0 || e.button === 2)
      call("Build", ...tile(e), rotated, e.button === 2);
  };
  canvas.onwheel = e => {
    e.preventDefault();
    size = Math.max(16, Math.min(96, size - Math.sign(e.deltaY) * 8));
    dirty = true;
  };

  const ground = ["#537255", "#886a50", "#64696a", "#31697c"];
  const deposit = ["", "#c9dce6", "#ee9457", "#283237", "#ad8650"];
  function box(x, y, w, h, color) {
    ctx.fillStyle = color;
    ctx.fillRect(x, y, w, h);
  }
  function paint(x, y, value) {
    ctx.save();
    ctx.translate(x * 32, y * 32);
    const ore = (value >> 2) & 7;
    const pattern = (x * 73 ^ y * 131) & 31;
    box(0, 0, 32, 32, ground[value & 3]);
    box(0, 0, 31, 31, pattern % 3 ? "#ffffff09" : "#0000000a");
    box(4 + pattern % 16, 3 + pattern % 22, 7, 3, "#ffffff1c");
    box(4, 6 + pattern % 19, 4, 4, "#10182023");
    if (ore) {
      box(4, 12, 24, 16, "#14212899");
      box(7, 9, 18, 15, deposit[ore]);
      box(10, 5, 10, 6, deposit[ore]);
      box(10, 5, 10, 4, "#ffffff55");
    }
    if (value & 192) {
      box(0, 0, 32, 32, "#15242c");
      box(2, 2, 28, 26, "#526978");
      box(2, 2, 28, 2, "#a9bac0");
      box(6, 7, 20, 17, "#21313c");
      for (let i = 0; i < 4; i++) box(8, 9 + i * 4, 16, 2, value & 128 ? "#ffc05b" : "#7894a0");
    }
    ctx.restore();
  }

  function draw() {
    cameraX = Math.round(canvas.width / 2 - player.x * size / units);
    cameraY = Math.round(canvas.height / 2 - player.y * size / units);
    const left = Math.floor(-cameraX / size), top = Math.floor(-cameraY / size);
    const w = Math.ceil(canvas.width / size) + 1, h = Math.ceil(canvas.height / size) + 1;
    const key = [left, top, w, h].join();
    if (lastRegion !== key) {
      region = call("Region", left, top, w, h);
      lastRegion = key;
    }
    ctx.setTransform(size / 32, 0, 0, size / 32, cameraX, cameraY);
    for (let i = 0; i < region.length; i++) paint(left + i % w, top + Math.floor(i / w), region[i]);
    ctx.save();
    ctx.translate(player.x * 32 / units, player.y * 32 / units);
    box(-11, 6, 22, 6, "#12202a90");
    box(-8, -6, 16, 16, "#1c2b36");
    box(-6, -4, 12, 10, "#e67b38");
    box(-8, -12, 16, 10, "#ffcf70");
    box(-10, -6, 20, 3, "#ed9635");
    box(-5, -3, 10, 5, "#173343");
    box(-3, -3, 6, 2, "#8de5e7");
    ctx.restore();
    el("coords").textContent = "TERRA  " + Math.floor(player.x / units) + ", " + Math.floor(player.y / units);
    el("target").textContent = "";
    if (!pointer) return;
    const cells = call("Preview", ...tile(pointer), rotated);
    el("target").textContent = cells.find(c => c.reason)?.reason || "Buildable";
    ctx.strokeStyle = "white";
    ctx.lineWidth = 1.5;
    for (const cell of cells) {
      const x = cell.x * 32, y = cell.y * 32;
      box(x, y, 32, 32, cell.reason ? "#fb5a4966" : "#72ffe249");
      ctx.strokeRect(x, y, 32, 32);
      if (cell.reason) {
        ctx.beginPath();
        ctx.moveTo(x, y); ctx.lineTo(x + 32, y + 32);
        ctx.moveTo(x + 32, y); ctx.lineTo(x, y + 32);
        ctx.stroke();
      }
    }
  }

  let previous = performance.now(), debt = 0;
  document.addEventListener("visibilitychange", () => { previous = performance.now(); keys.clear(); });
  function frame(now) {
    debt += Math.max(0, now - previous) * hz / 1000;
    previous = now;
    const ticks = Math.min(8, Math.floor(debt));
    debt -= ticks;
    if (ticks) {
      const axis = (a, b) => Number(keys.has(a)) - Number(keys.has(b));
      const next = call("Advance", ticks, axis("KeyD", "KeyA"), axis("KeyS", "KeyW"));
      if (next.status) {
        report(next.status);
        lastRegion = null;
        dirty = true;
      }
      if (next.x !== player.x || next.y !== player.y) dirty = true;
      player = next;
    }
    if (dirty) { draw(); dirty = false; }
    requestAnimationFrame(frame);
  }
  draw();
  document.querySelectorAll("button").forEach(button => button.disabled = false);
  el("loading").hidden = true;
  requestAnimationFrame(frame);
};
