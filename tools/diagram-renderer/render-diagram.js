const fs = require("fs");
const path = require("path");
const { JSDOM } = require("jsdom");

async function main() {
  const payloadPath = process.argv[2];
  if (!payloadPath) {
    throw new Error("Payload path is required.");
  }

  const rawPayload = fs.readFileSync(path.resolve(payloadPath), "utf8").replace(/^\uFEFF/, "");
  const payload = JSON.parse(rawPayload);
  const mermaidText = String(payload.mermaidText || "").trim();
  if (!mermaidText) {
    throw new Error("Mermaid text is required.");
  }

  const dom = new JSDOM("<!DOCTYPE html><html><body><div id=\"root\"></div></body></html>", {
    pretendToBeVisual: true
  });

  const { window } = dom;
  global.window = window;
  global.document = window.document;
  global.navigator = window.navigator;
  global.Element = window.Element;
  global.HTMLElement = window.HTMLElement;
  global.SVGElement = window.SVGElement;
  global.XMLSerializer = window.XMLSerializer;
  global.DOMParser = window.DOMParser;
  global.getComputedStyle = window.getComputedStyle.bind(window);
  global.btoa = (value) => Buffer.from(String(value), "utf8").toString("base64");
  global.atob = (value) => Buffer.from(String(value), "base64").toString("utf8");
  global.performance = window.performance;
  global.requestAnimationFrame = window.requestAnimationFrame.bind(window);
  global.cancelAnimationFrame = window.cancelAnimationFrame.bind(window);

  if (!window.SVGElement.prototype.getBBox) {
    window.SVGElement.prototype.getBBox = function getBBox() {
      const text = String(this.textContent || "");
      const width = Math.max(48, Math.round(text.length * 8.5));
      return { x: 0, y: 0, width, height: 24 };
    };
  }

  if (!window.SVGElement.prototype.getComputedTextLength) {
    window.SVGElement.prototype.getComputedTextLength = function getComputedTextLength() {
      const text = String(this.textContent || "");
      return Math.max(48, Math.round(text.length * 8.5));
    };
  }

  const mermaidModule = await import("mermaid");
  const mermaid = mermaidModule.default || mermaidModule;

  mermaid.initialize({
    startOnLoad: false,
    securityLevel: "loose",
    theme: payload.theme === "dark" ? "dark" : "neutral",
    deterministicIds: true,
    fontFamily: "Segoe UI, Arial",
    flowchart: {
      htmlLabels: false,
      curve: "basis",
      useMaxWidth: false,
      nodeSpacing: 60,
      rankSpacing: 90,
      padding: 18
    }
  });

  const host = window.document.getElementById("root");
  const renderId = "diagram_" + createStableHash(mermaidText);
  const renderResult = await mermaid.render(renderId, mermaidText, host);
  const svg = normalizeSvg(renderResult.svg, payload.title || "Architecture Diagram");

  process.stdout.write(JSON.stringify({ svg }));
}

function normalizeSvg(svgMarkup, title) {
  const dom = new JSDOM(svgMarkup, { contentType: "image/svg+xml" });
  const svg = dom.window.document.querySelector("svg");
  if (!svg) {
    throw new Error("Rendered output did not contain an SVG root.");
  }

  const width = parseDimension(svg.getAttribute("width"));
  const height = parseDimension(svg.getAttribute("height"));
  const viewBox = svg.getAttribute("viewBox");

  let targetWidth = width;
  let targetHeight = height;

  if ((!targetWidth || !targetHeight) && viewBox) {
    const parts = viewBox.split(/\s+/).map(Number).filter(Number.isFinite);
    if (parts.length === 4) {
      targetWidth = targetWidth || parts[2];
      targetHeight = targetHeight || parts[3];
    }
  }

  targetWidth = targetWidth || 2000;
  targetHeight = targetHeight || Math.round(targetWidth * 0.62);

  if (!viewBox) {
    svg.setAttribute("viewBox", "0 0 " + targetWidth + " " + targetHeight);
  }

  svg.setAttribute("width", String(targetWidth));
  svg.setAttribute("height", String(targetHeight));
  svg.setAttribute("style", "max-width:none;background:#ffffff");
  svg.setAttribute("xmlns", "http://www.w3.org/2000/svg");
  svg.setAttribute("xmlns:xlink", "http://www.w3.org/1999/xlink");

  if (!svg.querySelector("title")) {
    const titleElement = dom.window.document.createElementNS("http://www.w3.org/2000/svg", "title");
    titleElement.textContent = title;
    svg.insertBefore(titleElement, svg.firstChild);
  }

  return "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" + svg.outerHTML;
}

function parseDimension(value) {
  if (!value) {
    return 0;
  }

  const match = /([0-9.]+)/.exec(value);
  return match ? Number(match[1]) : 0;
}

function createStableHash(text) {
  let hash = 0;
  for (let index = 0; index < text.length; index += 1) {
    hash = ((hash << 5) - hash) + text.charCodeAt(index);
    hash |= 0;
  }

  return Math.abs(hash).toString(16);
}

main().catch((error) => {
  process.stdout.write(JSON.stringify({ error: error && error.message ? error.message : String(error) }));
  process.exit(1);
});
