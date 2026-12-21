"use strict";
window.startGame = (game, hz, units) => {
  const call = (name, ...args) => game.invokeMethod(name, ...args);
  const el = id => document.getElementById(id);
  const canvas = el("map");
  const ctx = canvas.getContext("2d");
  const keys = new Set();
  const slot = "gregtorio.foundation.v1";
  let size = innerHeight < 740 ? 32 : 40, rotated = false, pointer, dirty = true, region, lastRegion;
  let cameraX = 0, cameraY = 0;
  let player = call("Advance", 0, 0, 0);
  const report = text => el("result").textContent = text;

  let mode = "mine", rigs = 0;
  function icon(canvas, name) {
    const c = canvas.getContext("2d");
    c.imageSmoothingEnabled = false;
    c.drawImage(art.sprites[name], 0, 0, canvas.width, canvas.height);
  }
  icon(el("rig"), "test_rig");
  function row(item, recipe) {
    const div = document.createElement("div");
    div.className = "row";
    const image = document.createElement("canvas");
    image.width = image.height = 26;
    icon(image, item.id.split(":")[1]);
    const amount = document.createElement("span");
    amount.textContent = recipe ? item.count + " / " + item.cost : item.count;
    if (recipe && item.count >= item.cost) amount.className = "ready";
    div.append(image, item.name, amount);
    return div;
  }
  function refresh() {
    const data = call("Inventory");
    rigs = data.items.find(i => i.id === "base:test_rig").count;
    el("capacity").textContent = data.used + " / " + data.capacity;
    el("meter").max = data.capacity;
    el("meter").value = data.used;
    el("items").replaceChildren(...data.items.map(i => row(i, false)));
    el("recipe").replaceChildren(...data.items.filter(i => i.cost).map(i => row(i, true)));
    el("craft").disabled = !!data.craftError;
    el("craft").title = data.craftError || "Craft one test rig";
  }
  function select(action) {
    mode = action;
    for (const id of ["mine", "build"]) el(id).setAttribute("aria-pressed", id === mode);
    dirty = true;
    report(mode === "mine" ? "Click to mine · Shift-click to return one" :
      rigs ? "Click to place · R rotates" : "Craft a rig first");
  }
  el("mine").onclick = () => select("mine");
  el("build").onclick = () => select("build");
  el("craft").onclick = () => call("Act", 0, 0, false, "craft");
  el("inventory").onclick = () => {
    el("panel").hidden = !el("panel").hidden;
    el("inventory").setAttribute("aria-expanded", !el("panel").hidden);
  };
  if (innerWidth < 850 || innerHeight < 620) el("inventory").click();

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
    const command = { KeyR:"rotate", KeyB:"build", KeyM:"mine", KeyI:"inventory", KeyC:"craft" }[e.code];
    if (command) {
      if (command === "craft" && el("craft").disabled) report(el("craft").title);
      else el(command).click();
    }
    keys.add(e.code);
  });
  el("rotate").onclick = () => { rotated = !rotated; select("build"); };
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
      refresh();
      report("Loaded");
    } catch { report("Cannot read this save"); }
  };
  const tile = e => [Math.floor((e.clientX - cameraX) / size), Math.floor((e.clientY - cameraY) / size)];
  canvas.onmousemove = e => { pointer = e; dirty = true; };
  canvas.onmouseleave = () => { pointer = null; dirty = true; };
  canvas.oncontextmenu = e => e.preventDefault();
  canvas.onmousedown = e => {
    if (e.button === 0 || e.button === 2)
      call("Act", ...tile(e), rotated, e.button === 2 ? "remove" :
        mode === "mine" && e.shiftKey ? "return" : mode);
  };
  canvas.onwheel = e => {
    e.preventDefault();
    size = Math.max(16, Math.min(96, size - Math.sign(e.deltaY) * 8));
    dirty = true;
  };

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
    ctx.imageSmoothingEnabled = false;
    for (let i = 0; i < region.length; i++) art.paint(ctx, left + i % w, top + Math.floor(i / w), region[i]);
    ctx.drawImage(art.sprites.player, player.x * 32 / units - 16, player.y * 32 / units - 16, 32, 32);
    el("coords").textContent = "TERRA  " + Math.floor(player.x / units) + ", " + Math.floor(player.y / units);
    const tip = el("target");
    tip.hidden = true;
    if (!pointer) return;
    const [tx, ty] = tile(pointer);
    let cells;
    if (mode === "mine") {
      const info = call("Inspect", tx, ty);
      cells = [{x:tx, y:ty, reason:info.name ? info.reason : null}];
      if (!info.water && !info.name && info.reason !== "Occupied") return;
      tip.textContent = info.name ? info.name + " · " + info.remaining + " left" : "Test rig";
      if (info.water) tip.textContent = info.reason;
      else if (info.reason === "Occupied") tip.textContent = "Rig · Right click to recover";
      else if (info.reason) tip.textContent += " · " + info.reason;
      if (info.name && info.reason !== "Occupied") tip.textContent += " · Shift-click to return";
    } else {
      cells = call("Preview", tx, ty, rotated);
      tip.textContent = cells.find(c => c.reason)?.reason || (rigs ? "Buildable" : "Craft first");
    }
    tip.hidden = false;
    tip.style.left = Math.max(0, Math.min(innerWidth - tip.offsetWidth - 8, pointer.clientX + 16)) + "px";
    tip.style.top = Math.max(4, pointer.clientY - 48) + "px";
    ctx.strokeStyle = "white";
    ctx.lineWidth = 1.5;
    for (const cell of cells) {
      const x = cell.x * 32, y = cell.y * 32;
      ctx.fillStyle = cell.reason || (mode === "build" && !rigs) ? "#fb5a4966" : "#72ffe249";
      ctx.fillRect(x, y, 32, 32);
      ctx.strokeRect(x, y, 32, 32);
      if (cell.reason || (mode === "build" && !rigs)) {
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
        refresh();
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
  refresh();
  el("loading").hidden = true;
  document.body.removeAttribute("inert");
  requestAnimationFrame(frame);
};
