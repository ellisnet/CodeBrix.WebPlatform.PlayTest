//! Canvas: ONE WebGPU canvas (the CodeBrix.WebPlatform.WebGpu packages: the canvas host, and the graphics library's
//! SpriteBatch) drawing a still picture of solid shapes in known colours, and, where WebGPU is not available (Firefox
//! here; Chrome started with WebGPU off), a visible message instead. A test cannot read the WebAssembly's state, so
//! the canvas element PUBLISHES it as attributes: `data-state` ("ready" once a frame is drawn), `data-frame-count`
//! (frames drawn so far), `data-surface` (the drawing surface's size in device pixels) and `data-adapter` (the GPU
//! adapter's name). Beside it, a plain 2D canvas drawn from Rust through web-sys, and two CSS animations for the
//! screenshot tests: a square that turns for ever and one that slides once, for four seconds.
//!
//! THE PICTURE (both canvases, CSS pixels on a 320x180 canvas): a dark blue background (#1e3a8a), a red square
//! (#ef4444) at 20,20 of 80x80, a green circle (#22c55e) at 200,90 of radius 50, and a yellow bar (#facc15) at
//! 20,140 of 280x20.

use codebrix_webgpu::glam::{Affine2, Vec2};
use codebrix_webgpu::{wgpu, CanvasFrame, CanvasLayers, CanvasRenderer, CanvasTarget, GpuContext, GpuUnavailable, RendererHandle, WebGpuBoundary, WebGpuCanvas};
use codebrix_webgpu_graphics::{BlendPreset, Color4, GraphicsContext, RectangleF, SpriteBatch, SpriteBatchBeginOptions};
use dioxus::prelude::*;
use wasm_bindgen::JsCast;

use crate::ui::{Page, Section, READOUT};
use crate::web;

/// The WebGPU canvas element's id.
pub const WEBGPU_CANVAS_ID: &str = "webgpu-canvas";

/// The 2D canvas element's id.
pub const CANVAS_2D_ID: &str = "canvas-2d";

/// The canvas page.
#[component]
pub fn Canvas() -> Element {
    rsx! {
        Page { title: "Canvas",
            Section { title: "WebGPU", id: "webgpu-section",
                WebGpuBoundary {
                    fallback: |reason: GpuUnavailable| rsx! {
                        div {
                            role: "status",
                            "data-testid": "webgpu-fallback",
                            "data-state": "unavailable",
                            class: "rounded bg-amber-100 p-3 text-sm text-amber-900 dark:bg-amber-950 dark:text-amber-200",
                            "WebGPU is not available in this browser ({reason.advice()}), so the WebGPU picture is not drawn."
                        }
                    },
                    ShapesCanvas {}
                }
            }
            Section { title: "2D canvas", id: "canvas-2d-section",
                canvas {
                    id: CANVAS_2D_ID,
                    width: "320",
                    height: "180",
                    role: "img",
                    "aria-label": "The fixture picture drawn on a 2D canvas",
                    "data-testid": "canvas-2d",
                    class: "rounded ring-1 ring-slate-300",
                    onmounted: move |_| draw_2d(),
                }
                p { class: READOUT, "data-testid": "canvas-2d-state", "2D canvas drawn from Rust through web-sys." }
            }
            Section { title: "Animations", id: "animation-section",
                // Two CSS animations (keyframe rules in tailwind.css: the policy refuses inline styles), for screenshots
                // that wait for a settled page or stop animations: one that never ends, one that ends after 4 s.
                div { class: "flex h-12 items-center gap-8",
                    div {
                        class: "playtest-spin h-8 w-8 rounded bg-sky-700",
                        role: "img",
                        "aria-label": "A square that turns for ever",
                        "data-testid": "spinner",
                    }
                    div {
                        class: "playtest-slow-slide h-8 w-8 rounded bg-emerald-600",
                        role: "img",
                        "aria-label": "A square that slides once, for four seconds",
                        "data-testid": "slow-slider",
                    }
                }
            }
        }
    }
}

/// The WebGPU canvas (only made where WebGPU works).
#[component]
fn ShapesCanvas() -> Element {
    let gpu = codebrix_webgpu::use_gpu();
    let layers = use_hook(|| CanvasLayers::single(RendererHandle::new(Shapes::new(&gpu))));
    let adapter = adapter_name(&gpu);
    rsx! {
        p { class: READOUT, "data-testid": "webgpu-adapter", "WebGPU adapter: {adapter}" }
        WebGpuCanvas {
            context: gpu.clone(),
            layers,
            clear_color: wgpu::Color { r: srgb(0x1e), g: srgb(0x3a), b: srgb(0x8a), a: 1.0 },
            id: WEBGPU_CANVAS_ID,
            label: "The fixture picture drawn with WebGPU: a red square, a green circle and a yellow bar on dark blue.",
            class: "h-[180px] w-[320px] rounded",
            interactive: false,
        }
    }
}

/// The layer that draws the picture and publishes the canvas's state on its element.
struct Shapes {
    graphics: GraphicsContext,
    batch: Option<SpriteBatch>,
    frames: u64,
    adapter: String,
}

impl Shapes {
    fn new(gpu: &GpuContext) -> Shapes {
        Shapes { graphics: GraphicsContext::wrap_gpu_context(gpu), batch: None, frames: 0, adapter: adapter_name(gpu) }
    }
}

impl CanvasRenderer for Shapes {
    fn prepare(&mut self, _context: &GpuContext, _target: &CanvasTarget) {
        match SpriteBatch::new(&self.graphics) {
            Ok(batch) => self.batch = Some(batch),
            Err(error) => web::console_error(&format!("canvas: {error}")),
        }
    }

    fn render(&mut self, frame: &mut CanvasFrame<'_>) {
        let ratio = frame.info.pixel_ratio as f32;
        let (width, height) = (frame.info.width, frame.info.height);
        let graphics = self.graphics.clone();
        if let Some(batch) = self.batch.as_mut() {
            let mut graphics_frame = graphics.begin_canvas_frame(frame, None);
            match graphics_frame.begin_render_pass(None, None) {
                Ok(mut pass) => {
                    let options = SpriteBatchBeginOptions { transform: Affine2::from_scale(Vec2::splat(ratio)), blend: BlendPreset::AlphaBlend };
                    if batch.begin(&pass, options).is_ok() {
                        batch.fill_rectangle(RectangleF::new(20.0, 20.0, 80.0, 80.0), colour(0xef, 0x44, 0x44));
                        batch.fill_circle(Vec2::new(200.0, 90.0), 50.0, colour(0x22, 0xc5, 0x5e), 0);
                        batch.fill_rectangle(RectangleF::new(20.0, 140.0, 280.0, 20.0), colour(0xfa, 0xcc, 0x15));
                        let _ = batch.end(&mut pass);
                    }
                }
                Err(error) => web::console_error(&format!("canvas: {error}")),
            };
        }
        for error in graphics.take_errors() {
            web::console_error(&format!("canvas: {error}"));
        }
        self.frames += 1;
        // The state a test reads: on the canvas element itself (the application's attributes; the host sets none of
        // these). Every frame for the count; the rest does not change.
        if let Some(canvas) = web::element::<web_sys::Element>(WEBGPU_CANVAS_ID) {
            let _ = canvas.set_attribute("data-frame-count", &self.frames.to_string());
            if self.frames == 1 {
                let _ = canvas.set_attribute("data-state", "ready");
                let _ = canvas.set_attribute("data-adapter", &self.adapter);
                let _ = canvas.set_attribute("data-testid", "webgpu-canvas");
            }
            let _ = canvas.set_attribute("data-surface", &format!("{width}x{height}"));
        }
    }
}

/// The GPU adapter as the browser describes it: its name, or - where the browser gives none - its backend and kind.
fn adapter_name(gpu: &GpuContext) -> String {
    let info = gpu.adapter_info();
    if info.name.is_empty() {
        format!("{:?} {:?}", info.backend, info.device_type)
    } else {
        info.name
    }
}

/// A colour from 8-bit sRGB components, as the linear colour the graphics library takes.
fn colour(r: u8, g: u8, b: u8) -> Color4 {
    Color4::new(srgb(r) as f32, srgb(g) as f32, srgb(b) as f32, 1.0)
}

/// One 8-bit sRGB component as a linear value.
fn srgb(value: u8) -> f64 {
    let c = value as f64 / 255.0;
    if c <= 0.04045 {
        c / 12.92
    } else {
        ((c + 0.055) / 1.055).powf(2.4)
    }
}

/// Draws the picture on the 2D canvas.
fn draw_2d() {
    let Some(canvas) = web::element::<web_sys::HtmlCanvasElement>(CANVAS_2D_ID) else {
        return;
    };
    let Some(context) = canvas.get_context("2d").ok().flatten().and_then(|c| c.dyn_into::<web_sys::CanvasRenderingContext2d>().ok()) else {
        return;
    };
    context.set_fill_style_str("#1e3a8a");
    context.fill_rect(0.0, 0.0, 320.0, 180.0);
    context.set_fill_style_str("#ef4444");
    context.fill_rect(20.0, 20.0, 80.0, 80.0);
    context.set_fill_style_str("#22c55e");
    context.begin_path();
    let _ = context.arc(200.0, 90.0, 50.0, 0.0, std::f64::consts::TAU);
    context.fill();
    context.set_fill_style_str("#facc15");
    context.fill_rect(20.0, 140.0, 280.0, 20.0);
    let _ = canvas.set_attribute("data-state", "ready");
}
