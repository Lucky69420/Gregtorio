// Original 16-pixel sprites. The same art identifies items on the map and in the pack.
const art = (() => {
  function sprite(rows, colors) {
    const image = document.createElement("canvas");
    image.width = image.height = 16;
    const c = image.getContext("2d");
    rows.forEach((row, y) => [...row].forEach((ch, x) => {
      if (ch === ".") return;
      c.fillStyle = "#" + colors[Number(ch)];
      c.fillRect(x, y, 1, 1);
    }));
    return image;
  }
  const ore = [
    "................","................",".....0000.......","....033320......",
    "...0322220.000..","..0322222103320.","..0222211022210.",".00111101222110.",
    ".03200001111000.","032203332000320.","022032222102210.","011022211101110.",
    ".0001111100000..","....00000.......","................","................"
  ];
  const sprites = {
    iron_ore: sprite(ore, ["344659","657d91","aabfd1","e5fbfe"]),
    copper_ore: sprite(ore, ["60382e","ad5333","ed884a","ffcf88"]),
    coal: sprite(ore, ["131921","232836","39404e","727d88"]),
    stone: sprite([
      "................","................","................",".......0000.....",
      ".....0033330....","....033222220...","...0322222210...","...0222222110...",
      "..032222221110..","..022211111110..","..011111000000..","...000003322210.",
      "......022221110.",".......0000000..","................","................"
    ], ["413d38","766957","b2a288","e1d4b8"]),
    wood: sprite([
      ".......0........","......030.......",".....03320......","....0332220.....",
      "...033222110....","....022210......","...03322220.....","..0322222110....",
      ".022211111110...","...03322220.....","..0322222110....",".022221111110...",
      "..0011111000....",".....0440.......",".....0450.......","....004400......"
    ], ["193934","185346","2e8050","85b948","774829","ce9250"]),
    test_rig: sprite([
      "................",".00000000000000.",".03333333333330.",".03022222222020.",
      ".02200000000220.",".02204444440220.",".02200000000220.",".02204444440220.",
      ".02200000000220.",".02204444440220.",".02200000000220.",".03022222222020.",
      ".01111111111110.",".00000000000000.","................","................"
    ], ["182632","344558","627887","b2c7ca","ffc154"]),
    player: sprite([
      ".....000000.....","....03444420....","...0344444220...","...0444442220...",
      "..033333333320..","...0000000000...","...0156655510...","...0115555110...",
      "....00000000....","...0423333240...","..044211112440..","..011244442110..",
      "...0011111100...","....01100110....","...0111001110...","...0000000000..."
    ], ["12232b","35414b","cc6227","ffec99","ffb72f","298797","a0f7ff"])
  };
  const names = [null, "iron_ore", "copper_ore", "coal", "wood", "stone"];
  const colors = ["#5b804e", "#936e50", "#626966", "#28677c"];
  const cache = new Map();
  function terrain(kind, pattern) {
    const key = kind * 64 + pattern;
    if (cache.has(key)) return cache.get(key);
    const image = document.createElement("canvas");
    image.width = image.height = 16;
    const c = image.getContext("2d");
    c.fillStyle = colors[kind];
    c.fillRect(0, 0, 16, 16);
    c.fillStyle = ["#11271a0e", "#ffed8e09", "#00000005"][pattern % 3];
    c.fillRect(0, 0, 16, 16);
    let n = pattern;
    for (let i = 0; i < 10; i++) {
      n = (n * 1664525 + 1013904223) >>> 0;
      const x = n % 15, y = (n >> 17) & 15;
      c.fillStyle = i % 2 ? "#10202b21" : "#fcf59d24";
      c.fillRect(x, y, kind === 3 ? 5 : 2, 1);
      if (kind === 0 && i < 3) c.fillRect(x, y - 1, 1, 1);
    }
    cache.set(key, image);
    return image;
  }
  function paint(ctx, x, y, value) {
    const name = names[(value >> 2) & 7];
    const pattern = (x * 73 ^ y * 131 ^ x * y * 31) & 63;
    const tx = x * 32, ty = y * 32;
    ctx.drawImage(terrain(value & 3, pattern), tx, ty, 32, 32);
    if (value & 192) {
      ctx.fillStyle = "#263844";
      ctx.fillRect(tx, ty, 32, 32);
      ctx.drawImage(sprites.test_rig, tx, ty, 32, 32);
      if (value & 128) {
        ctx.fillStyle = "#80ffce";
        ctx.fillRect(tx + 5, ty + 5, 5, 4);
      }
    } else if (value & 32) {
      ctx.fillStyle = "#20302088";
      ctx.fillRect(tx + 5, ty + 13, 22, 8);
      ctx.fillRect(tx + 10, ty + 10, 12, 14);
    } else if (name) {
      ctx.fillStyle = "#0e1e2455";
      ctx.fillRect(tx + 4, ty + 21, 25, 7);
      ctx.drawImage(sprites[name], tx, ty, 32, 32);
    }
  }
  return { paint, sprites };
})();
