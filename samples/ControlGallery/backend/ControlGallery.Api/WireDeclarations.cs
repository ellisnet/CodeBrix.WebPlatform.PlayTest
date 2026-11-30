using CodeBrix.WebPlatform.Core.Mapping;

//What this backend declares about itself for the generated frontend code: the value every
//state-changing request must carry in X-Requested-With. The platform's backend library reads it
//back from here, and the generated client code of the frontend application sends it. A test that
//calls a POST endpoint itself (POST /api/test/reset) sends the same header.
[assembly: WireRequestMarker("ControlGallery")]
