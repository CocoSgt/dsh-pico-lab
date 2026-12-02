// DSH's own black-and-white look: everything from --dsw-alias-* variables, no theme colour of our own.
// The stage is the one dark surface in both themes: it shows what the headset shows.
export const CSS = `
.plb,.plb-over{--bg:var(--dsw-alias-bg-base,#fff);--pop:var(--dsw-alias-bg-layer-2,#fff);--ink:var(--dsw-alias-label-primary,#0f1115);--mut:var(--dsw-alias-label-secondary,#61666b);--dim:var(--dsw-alias-label-tertiary,#81858c);--line:var(--dsw-alias-border-l2,#0000001a);--hair:var(--dsw-alias-border-l1,#0000000a);--hov:var(--dsw-alias-interactive-bg-hover,#2631480f);--fill:color-mix(in srgb,var(--ink) 5%,transparent);--solid:var(--dsw-alias-button-primary-fill,#0f1115);--on:var(--dsw-alias-label-primary-foreground,#fff);--bad:var(--dsw-alias-state-error-primary,#ec1313);--good:var(--dsw-alias-state-success-primary,#1a9a4b);--warn:var(--dsw-alias-state-warning-primary,#c27700);
--night:#05070d;--stars:radial-gradient(1.2px 1.2px at 12% 22%,#fffc 50%,#0000 51%),radial-gradient(1px 1px at 27% 64%,#fff9 50%,#0000 51%),radial-gradient(1.4px 1.4px at 41% 13%,#fff8 50%,#0000 51%),radial-gradient(1px 1px at 58% 78%,#fff7 50%,#0000 51%),radial-gradient(1.2px 1.2px at 69% 31%,#fffb 50%,#0000 51%),radial-gradient(1px 1px at 83% 58%,#fff8 50%,#0000 51%),radial-gradient(1px 1px at 91% 17%,#fff9 50%,#0000 51%),radial-gradient(1px 1px at 6% 83%,#fff6 50%,#0000 51%),radial-gradient(1px 1px at 76% 88%,#fff5 50%,#0000 51%),radial-gradient(1px 1px at 49% 44%,#fff4 50%,#0000 51%),radial-gradient(ellipse 80% 60% at 50% 118%,#1a2750 0,#0000 70%),radial-gradient(ellipse 50% 40% at 85% -10%,#1b1a3a 0,#0000 70%),#05070d;
--ease:cubic-bezier(.2,.8,.2,1);background:var(--bg);color:var(--ink)}
.plb{height:100%;min-height:0;display:flex;flex-direction:column;overflow:hidden;font-size:14px;line-height:1.55;container-type:inline-size;position:relative;-webkit-font-smoothing:antialiased}
.plb *{box-sizing:border-box}.plb :is(p,h1,h2,h3,h4,ul,ol,dl,dd,blockquote){margin:0}.plb :is(h1,h2,h3,h4){font:inherit}.plb :is(ul,ol){padding:0;list-style:none}
.plb :is(button,input,textarea){font:inherit;color:inherit}.plb button{border:0;background:none;padding:0;cursor:pointer;text-align:inherit}.plb button:disabled{cursor:default;opacity:.35}
.plb :is(button,input,textarea,a):focus-visible{outline:2px solid var(--ink);outline-offset:2px}
.plb svg{flex:none}.plb .grow{flex:1;min-width:0}.plb .row{display:flex;align-items:center;gap:10px}.plb .mut{color:var(--mut)}.plb .small{font-size:12.5px}.plb .center{text-align:center}
.plb .err{color:var(--bad);font-size:13px;margin-top:8px}
.plb .text{display:inline-flex;align-items:center;gap:6px;color:var(--mut);padding:5px 9px;border-radius:8px;white-space:nowrap;font-size:13px;transition:background .15s,color .15s}.plb .text:hover:not(:disabled){color:var(--ink);background:var(--hov)}
.plb .solid{display:inline-flex;align-items:center;justify-content:center;gap:7px;background:var(--solid);color:var(--on);border-radius:999px;padding:0 17px;height:36px;white-space:nowrap;font-weight:500;transition:opacity .15s,transform .15s}.plb .solid:hover:not(:disabled){opacity:.86}.plb .solid:active:not(:disabled){transform:scale(.97)}.plb .solid.small{height:28px;padding:0 13px;font-size:13px}
.plb .line{display:inline-flex;align-items:center;gap:7px;border:1px solid var(--line);border-radius:999px;padding:0 15px;height:36px;white-space:nowrap;transition:background .15s}.plb .line:hover:not(:disabled){background:var(--hov)}.plb .line.small{height:28px;padding:0 12px;font-size:13px}
.plb .icon{width:30px;height:30px;border-radius:50%;display:inline-grid;place-items:center;color:var(--mut);flex:none}.plb button.icon:hover{background:var(--hov);color:var(--ink)}.plb .icon.small{width:24px;height:24px}.plb .icon.off{color:var(--dim);opacity:.6}
.plb .spin{display:inline-block;vertical-align:-2px;width:13px;height:13px;border-radius:50%;border:2px solid currentColor;border-right-color:transparent;animation:plb-r .8s linear infinite;flex:none}@keyframes plb-r{to{transform:rotate(1turn)}}
.plb [data-tip]{position:relative}.plb [data-tip]:hover::after{content:attr(data-tip);position:absolute;left:50%;bottom:calc(100% + 7px);transform:translateX(-50%);width:max-content;max-width:260px;white-space:normal;background:var(--solid);color:var(--on);font-size:12px;font-weight:400;line-height:1.45;letter-spacing:0;padding:6px 9px;border-radius:8px;z-index:40;pointer-events:none;text-align:left}
.plb :is(.top,.st-top) [data-tip]:hover::after{bottom:auto;top:calc(100% + 7px);left:auto;right:0;transform:none}.plb .top .brand[data-tip]:hover::after{left:0;right:auto}
.plb .sure{display:flex;flex-wrap:wrap;align-items:center;gap:6px 10px;padding:9px 9px 9px 13px;border-radius:14px;background:var(--fill);font-size:12.5px;line-height:1.5;animation:plb-in .2s var(--ease)}.plb .sure>span:first-child{flex:1 1 180px}.plb .sure-b{display:flex;align-items:center;gap:4px;margin-left:auto}
.plb .loading{flex:1;display:grid;place-items:center;color:var(--dim);min-height:200px}
.plb :is(.go,.ring,.badmark,.bead,.dot,.okdot,.dotw,.spin,.icon,.glass:not(.text-b)){corner-shape:round}
@keyframes plb-in{from{opacity:0;transform:translateY(8px)}}@keyframes plb-fade{from{opacity:0}}

.plb .top{flex:none;display:flex;align-items:center;gap:6px;height:48px;padding:0 max(16px,var(--dsh-frame-trailing-clearance,0px)) 0 max(16px,var(--dsh-frame-leading-clearance,0px))}
html[data-platform='darwin'] .plb .top{-webkit-app-region:drag}html[data-platform='darwin'] .plb .top :is(button,.switch){-webkit-app-region:no-drag}
.plb .brand{display:inline-flex;align-items:center;gap:8px;padding:5px 8px;border-radius:9px;font-size:14.5px}.plb .brand b{font-weight:600;letter-spacing:-.01em}.plb .brand:hover{background:var(--hov)}
.plb .top .sep{color:var(--dim);opacity:.6}
.plb .switch{position:relative}.plb .crumb{display:inline-flex;align-items:center;gap:5px;padding:5px 8px;border-radius:9px;color:var(--ink)}.plb .crumb b{font-weight:500;max-width:240px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}.plb .crumb svg{color:var(--dim)}.plb .crumb:hover,.plb .crumb[aria-expanded=true]{background:var(--hov)}
.plb .menu{position:absolute;top:calc(100% + 6px);left:0;z-index:30;width:290px;max-height:60vh;overflow:auto;padding:6px;border-radius:14px;background:var(--pop);border:1px solid var(--line);box-shadow:0 12px 40px #00000026,0 2px 6px #0000000f;animation:plb-in .18s var(--ease)}
.plb .menu button{display:flex;align-items:center;gap:10px;width:100%;padding:6px 8px;border-radius:9px}.plb .menu button:hover,.plb .menu button.on{background:var(--hov)}.plb .menu b{display:block;font-weight:500;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}.plb .menu small{display:block;font-size:11.5px;color:var(--dim);font-family:ui-monospace,SFMono-Regular,Menlo,monospace}
.plb .menu hr{border:0;border-top:1px solid var(--hair);margin:5px 2px}
.plb .mthumb{flex:none;width:52px;height:26px;border-radius:6px;overflow:hidden;background:var(--stars);display:grid;place-items:center}.plb .mthumb img{width:100%;height:100%;object-fit:cover;filter:brightness(1.7)}.plb .mthumb .blank b{display:none}.plb .mthumb.plus{background:var(--fill);color:var(--mut)}
.plb .envpill{display:inline-flex;align-items:center;gap:6px;height:28px;padding:0 10px;border-radius:999px;font-size:12.5px;color:var(--dim);white-space:nowrap;transition:background .15s,color .15s}.plb .envpill:hover{background:var(--hov);color:var(--ink)}
.plb .top .text.on{color:var(--ink);background:var(--fill)}.plb .envpill.need{color:var(--ink);border:1px solid var(--line)}.plb .dotw{width:7px;height:7px;border-radius:50%;background:var(--warn)}

.plb .page{flex:1;min-height:0;overflow:auto;animation:plb-in .32s var(--ease) backwards}.plb .page:has(.world){overflow:hidden;display:flex}
.plb .home{max-width:1080px;margin:0 auto;padding:0 28px 64px}.plb .home.solo{min-height:100%;display:flex;flex-direction:column;justify-content:center;padding-bottom:14vh}
.plb .start{padding-top:min(13vh,120px);text-align:center}.plb .start.solo{padding-top:0}
.plb .start h1{font-size:34px;font-weight:650;letter-spacing:-.025em;line-height:1.2}.plb .start .sub{color:var(--mut);margin-top:10px;font-size:15px}
.plb .ask{display:flex;align-items:flex-end;gap:10px;max-width:680px;margin:30px auto 0;padding:11px 11px 11px 22px;border-radius:26px;border:1px solid var(--line);background:var(--pop);box-shadow:0 1px 2px #0000000a,0 10px 32px #0000000f;transition:border-color .2s,box-shadow .2s}
.plb .ask:focus-within{border-color:color-mix(in srgb,var(--ink) 34%,transparent);box-shadow:0 1px 2px #0000000a,0 14px 40px #00000017}
.plb .ask textarea{flex:1;min-width:0;border:0;outline:0;background:none;resize:none;font-size:18px;line-height:1.5;padding:7px 0;max-height:120px;text-align:left}.plb .ask textarea::placeholder{color:var(--dim);opacity:.75}
.plb .ask .go{flex:none;width:42px;height:42px;border-radius:50%;display:grid;place-items:center;background:var(--solid);color:var(--on);transition:opacity .2s,transform .2s var(--ease)}.plb .ask .go:disabled{opacity:.18}.plb .ask .go:hover:not(:disabled){transform:scale(1.06)}
.plb .start .hint{margin-top:14px;font-size:12.5px;color:var(--dim)}.plb .start .err{margin-top:14px}
.plb .ideas{display:flex;flex-wrap:wrap;justify-content:center;gap:8px;max-width:760px;margin:26px auto 0;animation:plb-fade .4s}
.plb .ideas button{display:inline-flex;align-items:center;gap:6px;padding:6px 13px;border-radius:999px;border:1px solid var(--line);font-size:13px;color:var(--mut);transition:background .15s,color .15s,border-color .15s}.plb .ideas button:hover:not(:disabled){color:var(--ink);background:var(--hov)}.plb .ideas .ex{border-style:dashed}
.plb .envline{display:flex;align-items:center;gap:10px;max-width:680px;margin:26px auto 0;padding:9px 9px 9px 15px;border-radius:16px;border:1px solid var(--line);font-size:13.5px;animation:plb-in .3s var(--ease)}.plb .envline .lead{color:var(--warn);display:inline-grid}.plb .envline small{display:block;font-size:12px;color:var(--dim);white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
.plb .envline .sure{flex:1 1 100%}.plb .envline:has(.sure){flex-wrap:wrap}

.plb .gallery{margin-top:min(9vh,76px)}.plb .gallery h2{font-size:15px;font-weight:600}.plb .gallery .count{font-size:12.5px;color:var(--dim)}.plb .gallery .where{font:11.5px ui-monospace,SFMono-Regular,Menlo,monospace;color:var(--dim)}
.plb .cards{display:grid;grid-template-columns:repeat(auto-fill,minmax(250px,1fr));gap:22px 20px;margin-top:14px}
.plb .wcard{display:flex;flex-direction:column;gap:2px;animation:plb-in .4s var(--ease) backwards}.plb .wcard b{font-weight:600;font-size:15px;margin-top:10px}.plb .wcard small{font-size:12.5px;color:var(--dim)}
.plb .thumb{position:relative;display:block;aspect-ratio:2/1;border-radius:16px;overflow:hidden;background:var(--stars);transition:transform .3s var(--ease),box-shadow .3s}.plb .thumb img{width:100%;height:100%;object-fit:cover;filter:brightness(1.55) saturate(1.05);transition:transform .6s var(--ease)}
.plb .wcard:hover .thumb{transform:translateY(-3px);box-shadow:0 14px 34px #00000030}.plb .wcard:hover .thumb img{transform:scale(1.04)}
.plb .blank{position:absolute;inset:0;display:grid;place-items:center;color:#ffffffd9;font-size:19px;letter-spacing:.04em}.plb .blank b{font-weight:600;margin:0}
.plb .thumb em{position:absolute;right:9px;top:9px;font-style:normal;font-size:11.5px;color:#fff;background:#0009;backdrop-filter:blur(8px);padding:2px 8px;border-radius:999px}

.plb .world{flex:1;min-width:0;display:flex;height:100%}
.plb .wmain{flex:1;min-width:0;overflow:auto;padding:6px 28px 64px}.plb .wmain>*{max-width:1180px;margin-left:auto;margin-right:auto}
.plb .whead{padding:6px 2px 18px}.plb .whead h1{font-size:28px;font-weight:650;letter-spacing:-.02em;line-height:1.25}.plb .whead p{color:var(--mut);margin-top:2px}


.plb .stage{position:relative;aspect-ratio:2/1;border-radius:20px;overflow:hidden;background:var(--night);color:#fff;box-shadow:0 1px 2px #0000001f,0 18px 50px #0000002b}
.plb .stage.empty{background:var(--stars)}
.plb .stage>img{width:100%;height:100%;object-fit:cover;display:block;filter:brightness(1.4) saturate(1.05);animation:plb-fade .35s;cursor:zoom-in}
.plb .titlecard{position:absolute;inset:0;display:flex;flex-direction:column;align-items:center;justify-content:center;gap:10px;text-align:center;padding:0 10%;animation:plb-fade .6s}
.plb .titlecard small{font-size:12px;letter-spacing:.32em;color:#ffffff8c;text-indent:.32em}.plb .titlecard b{font-size:clamp(26px,4.6cqw,46px);font-weight:600;letter-spacing:.02em;line-height:1.2}.plb .titlecard span{color:#ffffffa6;font-size:14.5px}
.plb .st-note{position:absolute;left:0;right:0;bottom:18px;text-align:center;font-size:12.5px;color:#ffffff73}
.plb .st-top{position:absolute;top:12px;left:12px;right:12px;display:flex;align-items:center;gap:8px;pointer-events:none}.plb .st-top>*{pointer-events:auto}
.plb .pill{font-size:12px;padding:4px 11px;border-radius:999px;background:#0000008c;backdrop-filter:blur(10px);color:#ffffffe0}.plb .pill.num{font-variant-numeric:tabular-nums;color:#ffffffa6}
.plb .glass{width:32px;height:32px;border-radius:50%;display:inline-grid;place-items:center;background:#ffffff24;backdrop-filter:blur(10px);color:#fff;transition:background .15s,opacity .2s}.plb .glass:hover:not(:disabled){background:#ffffff40}
.plb .glass.text-b{width:auto;display:inline-flex;align-items:center;gap:6px;padding:0 12px;height:30px;border-radius:999px;font-size:12.5px}
.plb .stage .nav{position:absolute;top:50%;margin-top:-18px;width:36px;height:36px;opacity:0}.plb .stage .prev{left:12px}.plb .stage .next{right:12px}.plb .stage:hover .nav:not(:disabled){opacity:1}
.plb .caption{position:absolute;left:0;right:0;bottom:0;padding:56px 12% 22px;text-align:center;font-size:clamp(14px,1.9cqw,19px);line-height:1.5;color:#fff;text-shadow:0 1px 8px #000;background:linear-gradient(#0000,#000000b8);pointer-events:none;animation:plb-in .35s var(--ease)}
.plb .st-job{position:absolute;inset:0;display:flex;flex-direction:column;animation:plb-fade .3s}.plb .st-job.over{background:#05070dd9;backdrop-filter:blur(14px)}
.plb .st-jobmid{flex:1;display:flex;flex-direction:column;align-items:center;justify-content:center;gap:8px;text-align:center;padding:0 12%}.plb .st-jobmid b{font-size:19px;font-weight:600;margin-top:10px}.plb .st-jobmid>span{font-size:13px;color:#ffffffb3}.plb .st-jobmid small{font:11.5px ui-monospace,SFMono-Regular,Menlo,monospace;color:#ffffff66;max-width:100%;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;min-height:17px}
.plb .ring{width:42px;height:42px;border-radius:50%;border:2px solid #ffffff2e;border-top-color:#fff;animation:plb-r 1s linear infinite}.plb .badmark{width:42px;height:42px;border-radius:50%;display:grid;place-items:center;background:color-mix(in srgb,var(--bad) 85%,#000)}
.plb .st-job pre{flex:1;margin:0;overflow:auto;padding:54px 20px 18px;font:11.5px/1.55 ui-monospace,SFMono-Regular,Menlo,monospace;color:#ffffffc7;white-space:pre-wrap;word-break:break-all;background:#05070df2}
.plb .st-jobbar{position:absolute;top:12px;right:12px;display:flex;gap:6px}
.plb .st-job .bar{position:absolute;left:0;bottom:0;height:2px;width:36%;background:linear-gradient(90deg,#0000,#fff,#0000);animation:plb-bar 1.6s ease-in-out infinite}@keyframes plb-bar{from{transform:translateX(-100%)}to{transform:translateX(280%)}}
.plb .strip{display:flex;gap:6px;overflow-x:auto;padding:12px 3px 6px;scrollbar-width:none}.plb .strip::-webkit-scrollbar{display:none}
.plb .strip button{flex:none;width:92px;aspect-ratio:2/1;border-radius:8px;overflow:hidden;background:var(--night)}.plb .strip button.gap{margin-left:12px}.plb .strip button:hover img{filter:brightness(1.35)}.plb .strip button.on{outline:2px solid var(--ink);outline-offset:2px}.plb .strip button.on img{filter:brightness(1.9)}
.plb .strip img{width:100%;height:100%;object-fit:cover;display:block;filter:brightness(.85);transition:filter .2s}
.plb .stagebox.zoom{position:fixed;inset:0;z-index:60;background:#000;display:flex;flex-direction:column;align-items:center;justify-content:center;gap:6px;padding:20px;animation:plb-fade .25s}
.plb .zoom .stage{width:min(100%,calc((100cqh - 120px)*2));width:min(100%,calc((100vh - 140px)*2));border-radius:12px;box-shadow:none;container-type:inline-size}.plb .zoom .stage>img{cursor:zoom-out}.plb .zoom .strip{max-width:100%}.plb .zoom .strip button.on{outline-color:#fff}


.plb .flow li{position:relative;border-radius:16px;transition:background .25s}.plb .flow li.on{background:var(--fill)}
.plb .flow li:not(:last-child)::after{content:'';position:absolute;left:24.5px;top:40px;bottom:-8px;width:1px;background:var(--line)}
.plb .st-head{display:flex;align-items:center;gap:11px;width:100%;padding:10px 14px;border-radius:16px}.plb .flow li:not(.on) .st-head:hover{background:var(--hov)}
.plb .st-head b{font-weight:500}.plb .flow li.on .st-head b{font-weight:600}.plb .st-head small{font-size:12.5px;color:var(--dim);white-space:nowrap}
.plb .bead{position:relative;z-index:1;flex:none;width:22px;height:22px;border-radius:50%;display:grid;place-items:center;font-size:11.5px;font-weight:600;color:var(--dim);background:var(--bg);box-shadow:inset 0 0 0 1px var(--line);transition:background .25s,color .25s}
.plb .flow li.on .bead{background:var(--pop)}.plb .flow li.done .bead{color:var(--ink)}.plb .flow li.next .bead{background:var(--solid);color:var(--on);box-shadow:none}.plb .bead .spin{width:11px;height:11px;border-width:1.5px}
.plb .st-body{display:grid;grid-template-rows:0fr;transition:grid-template-rows .3s var(--ease)}.plb .st-body>div{min-height:0;overflow:hidden;padding:0 14px 0 47px;visibility:hidden;opacity:0;transition:opacity .2s,visibility 0s .2s}
.plb .flow li.on .st-body{grid-template-rows:1fr}.plb .flow li.on .st-body>div{visibility:visible;opacity:1;padding-bottom:16px;transition:opacity .3s .08s;animation:plb-ovf 0s .32s forwards}@keyframes plb-ovf{to{overflow:visible}}
.plb .st-body p{font-size:13px;color:var(--mut);line-height:1.6}.plb .st-body .fact{color:var(--dim);font-size:12.5px;margin-top:6px;display:flex;align-items:center;gap:4px;flex-wrap:wrap}
.plb .st-body blockquote{margin-top:10px;padding:10px 12px;border-radius:12px;background:var(--bg);box-shadow:inset 0 0 0 1px var(--hair);font-size:12.5px;line-height:1.6;color:var(--mut)}.plb .st-body blockquote span{display:-webkit-box;-webkit-line-clamp:4;-webkit-box-orient:vertical;overflow:hidden;overflow-wrap:anywhere}
.plb .acts{display:flex;flex-wrap:wrap;align-items:center;gap:6px;margin-top:12px}

.plb .chapters{}.plb .chapters h2{font-size:15px;font-weight:600}
.plb .chlist{margin-top:6px}.plb .ch{display:grid;grid-template-columns:1fr;gap:4px;padding:12px 0;border-top:1px solid var(--hair)}.plb .chapters>.row h2{display:none}.plb .ch-head{flex-direction:row!important;align-items:baseline!important;gap:8px!important}
.plb .ch-head{display:flex;flex-direction:column;align-items:flex-start;gap:1px;align-self:start;padding:5px 8px;margin-left:-8px;border-radius:10px;opacity:1!important}.plb .ch-head:hover:not(:disabled){background:var(--hov)}
.plb .ch-head .no{font:11.5px ui-monospace,SFMono-Regular,Menlo,monospace;color:var(--dim);letter-spacing:.08em}.plb .ch-head b{font-weight:600;font-size:15px}.plb .ch-head small{font-size:12px;color:var(--dim)}
.plb .ln{display:flex;align-items:center;gap:9px;padding:4px 8px 4px 5px;border-radius:10px;transition:background .15s}.plb .ln:hover{background:var(--hov)}.plb .ln.on{background:var(--fill)}
.plb .ln .tx{flex:1;min-width:0;text-align:left;line-height:1.5;padding:2px 0;opacity:1!important;cursor:pointer}.plb .ln .tx:disabled{cursor:default}
.plb .kind{flex:none;min-width:54px;white-space:nowrap;text-align:center;font-size:11.5px;padding:1px 7px;border-radius:999px;color:var(--dim);box-shadow:inset 0 0 0 1px var(--line)}.plb .kind.k-示{color:var(--on);background:var(--solid);box-shadow:none}
.plb .minis{display:flex;gap:4px;flex:none}.plb .minis button{width:44px;height:22px;border-radius:5px;overflow:hidden;background:var(--night)}.plb .minis button.on{outline:1.5px solid var(--ink);outline-offset:1px}.plb .minis img{width:100%;height:100%;object-fit:cover;display:block;filter:brightness(1);transition:filter .2s}.plb .minis button:hover img,.plb .minis button.on img{filter:brightness(1.9)}
.plb .problems{margin-top:10px;padding:10px 14px;border-radius:12px;background:color-mix(in srgb,var(--bad) 7%,transparent)}.plb .problems li{color:var(--bad);font-size:12.5px;white-space:pre-wrap;padding:2px 0}

.plb .stale{max-width:420px;text-align:center;display:flex;flex-direction:column;gap:6px}.plb .stale b{font-size:17px;font-weight:600}.plb .stale p{color:var(--mut);line-height:1.6}
.plb .props{display:flex;flex-direction:column;gap:14px}@keyframes plb-side{from{opacity:0;transform:translateX(16px)}}
.plb .side{flex:none;width:380px;display:flex;flex-direction:column;min-height:0;border-left:1px solid var(--hair);background:var(--bg);animation:plb-side .3s var(--ease)}
.plb .side-tabs{flex:none;display:flex;align-items:center;gap:2px;padding:6px 8px 6px 12px;border-bottom:1px solid var(--hair)}
.plb .side-tabs [role=tab]{display:inline-flex;align-items:baseline;gap:5px;padding:6px 10px;border-radius:9px;font-size:13.5px;color:var(--mut);transition:background .15s,color .15s}.plb .side-tabs [role=tab]:hover{background:var(--hov);color:var(--ink)}
.plb .side-tabs [role=tab].on{background:var(--fill);color:var(--ink);font-weight:600}.plb .side-tabs small{font-size:11.5px;font-weight:400;color:var(--dim)}
.plb .side-body{flex:1;min-height:0;overflow:auto;padding:12px 16px 40px}.plb .side-body>*{animation:plb-fade .2s}
.plb .side .minis{display:none}
.plb .field{display:flex;flex-direction:column;gap:5px}.plb .field>span{display:flex;align-items:center;gap:8px;font-size:12.5px;color:var(--mut)}.plb .field em{font-style:normal;display:inline-flex;align-items:center;gap:3px;font-size:11.5px;color:var(--dim);animation:plb-fade .2s}
.plb .field :is(input,textarea){width:100%;border:1px solid var(--line);border-radius:10px;background:none;padding:7px 10px;outline:0;resize:none;line-height:1.5;transition:border-color .15s}.plb .field :is(input,textarea):focus{border-color:color-mix(in srgb,var(--ink) 45%,transparent)}
.plb .field :is(input,textarea):disabled{background:var(--fill);border-color:transparent;color:var(--mut)}.plb .field .mono{font:12.5px/1.6 ui-monospace,SFMono-Regular,Menlo,monospace}
.plb .field small{font-size:11.5px;color:var(--dim)}.plb .field small.bad{color:var(--bad)}.plb .field[data-tip]:hover::after{left:0;transform:none;bottom:calc(100% - 14px)}
.plb .props dl{display:grid;grid-template-columns:auto 1fr;gap:6px 14px;font-size:12.5px;padding-top:12px;border-top:1px solid var(--hair)}.plb .props dt{color:var(--dim)}.plb .props .path{font:11.5px/1.5 ui-monospace,SFMono-Regular,Menlo,monospace;word-break:break-all;color:var(--mut)}
.plb .props>.line{align-self:flex-start}

.plb .sheet-wrap{position:absolute;inset:0;z-index:70;display:grid;place-items:center;padding:24px;background:#00000059;backdrop-filter:blur(3px);animation:plb-fade .2s}
.plb .sheet{width:min(540px,100%);max-height:min(84%,760px);display:flex;flex-direction:column;border-radius:22px;background:var(--pop);border:1px solid var(--line);box-shadow:0 30px 80px #00000040;animation:plb-pop .28s var(--ease)}.plb .sheet.wide{width:min(760px,100%)}@keyframes plb-pop{from{opacity:0;transform:translateY(10px) scale(.98)}}
.plb .sheet-head{display:flex;align-items:center;padding:16px 14px 6px 22px}.plb .sheet-head h2{font-size:17px;font-weight:600}
.plb .sheet-body{overflow:auto;padding:6px 22px 22px;display:flex;flex-direction:column;gap:10px}.plb .sheet-body h3{font-size:12.5px;color:var(--dim);margin-top:8px}
.plb .env-top{display:flex;align-items:center;flex-wrap:wrap;gap:8px}.plb .env-sum{display:flex;align-items:center;gap:8px;font-size:15px}.plb .env-sum b{font-weight:650}
.plb .okdot{width:20px;height:20px;border-radius:50%;display:inline-grid;place-items:center;background:var(--good);color:#fff}
.plb .runline{border-radius:12px;background:var(--fill);padding:8px 8px 8px 14px;font-size:13px}.plb .runline small{display:block;font:11.5px ui-monospace,SFMono-Regular,Menlo,monospace;color:var(--dim);white-space:nowrap;overflow:hidden;text-overflow:ellipsis}.plb .runline.bad{color:var(--bad)}
.plb .runline pre{margin:8px 6px 4px 0;max-height:200px;overflow:auto;font:11.5px/1.5 ui-monospace,SFMono-Regular,Menlo,monospace;color:var(--mut);white-space:pre-wrap;word-break:break-all}
.plb .deps li{display:flex;align-items:flex-start;gap:12px;padding:11px 0;border-top:1px solid var(--hair)}.plb .deps li:first-child{border-top:0}
.plb .deps b{display:block;font-weight:500}.plb .deps small{display:block;color:var(--dim);font-size:12.5px;overflow-wrap:anywhere}
.plb .deps .dot{width:20px;height:20px;border-radius:50%;flex:none;display:grid;place-items:center;margin-top:1px;box-shadow:inset 0 0 0 1.5px var(--line);color:var(--mut)}.plb .deps .dot .spin{width:11px;height:11px;border-width:1.5px}
.plb .deps .ok .dot{color:var(--good);box-shadow:none;background:color-mix(in srgb,var(--good) 12%,transparent)}.plb .deps .miss .dot{box-shadow:inset 0 0 0 1.5px var(--warn)}
.plb .manual{display:flex;align-items:flex-start;gap:8px;margin-top:6px;padding:8px 10px;border-radius:10px;background:var(--fill);font-size:12.5px;color:var(--mut);word-break:break-all}.plb .manual span{flex:1}
.plb .fold{display:inline-flex;align-items:center;gap:6px;align-self:flex-start;font-size:13px;color:var(--mut);padding:5px 8px;margin-left:-8px;border-radius:8px}.plb .fold:hover{background:var(--hov);color:var(--ink)}
.plb .quote{padding:12px 14px;border-radius:14px;background:var(--fill);display:flex;flex-direction:column;gap:6px}.plb .quote pre{margin:0;white-space:pre-wrap;font:12.5px/1.65 inherit;color:var(--mut);max-height:220px;overflow:auto}

@container (max-width:1100px){.plb .side{width:340px}}
@container (max-width:900px){.plb .side{position:absolute;right:0;top:48px;bottom:0;z-index:20;box-shadow:-20px 0 50px #0000001f}}
@container (max-width:640px){.plb .home,.plb .wmain{padding-left:16px;padding-right:16px}.plb .start h1{font-size:26px}.plb .ask textarea{font-size:16px}.plb .minis{display:none}.plb .gallery .where{display:none}.plb .envpill{font-size:0;gap:0}.plb .whead h1{font-size:23px}}
@media (prefers-reduced-motion:reduce){.plb *,.plb *::after{animation-duration:.01s!important;transition-duration:.01s!important}}

.plb-over{position:absolute;inset:0;top:var(--dsh-frame-chrome-top,0px);z-index:1}
.plb-side-btn{display:flex;align-items:center;gap:8px;border:0;background:none;cursor:pointer;color:var(--dsw-alias-label-primary,#0f1115);font:inherit;font-size:14px}.plb-side-btn.wide{width:calc(100% - 4px);height:34px;margin:4px 2px 0;padding:6px;border-radius:12px}.plb-side-btn.wide svg{margin:0 2px}.plb-side-btn.rail{justify-content:center;width:36px;height:36px;margin:8px 0 0;padding:0;border-radius:12px}.plb-side-btn:hover,.plb-side-btn.here{background:var(--dsw-alias-interactive-bg-hover,#2631480f)}.plb-side-btn svg{flex:none}
`
