import renderingModule from "./swibo-ssg-docs-edge.wasm";
import siteData from "./site-data.json";
import routes from "./routes.json";
import { createOnDemandWorker } from "./lib/on-demand.js";

export default createOnDemandWorker({
  module: renderingModule,
  siteData: new Uint8Array(siteData),
  routes: routes.onDemand,
  formRoutes: routes.forms,
  warmUpPath: "/on-demand/",
});
