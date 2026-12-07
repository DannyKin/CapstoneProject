using System.Net;

// Serves a browser-origin map page; the browser key is intentionally visible
// to the WebView and must be restricted to the map API and authorized origins.
public static class GoogleMapPage
{
    public static IResult Render(IConfiguration config, HttpContext context)
    {
        context.Response.Headers.CacheControl = "no-store";
        string? key = config["GoogleMaps:ApiKey"];
        if (string.IsNullOrWhiteSpace(key))
            return Results.Content("<html><body>Google Maps key is not configured.</body></html>", "text/html");
        return Results.Content(Page.Replace("__MAP_KEY__", WebUtility.HtmlEncode(Uri.EscapeDataString(key))), "text/html; charset=utf-8");
    }

    private const string Page = """
<!doctype html><html><head><meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<meta name="referrer" content="strict-origin-when-cross-origin">
<style>html,body,#map{height:100%;width:100%;margin:0} #status{position:absolute;top:8px;left:8px;right:8px;background:white;padding:8px;border-radius:6px;font:14px sans-serif;z-index:2} #status[hidden]{display:none}</style>
</head><body><div id="map"></div><div id="status">Loading Google Maps…</div>
<script>
let map, line, markers=[], positionMarker, pendingRoute, pendingPosition, routeBounds, following=true, userPanned=false, cameraStarted=false;
function status(text){const el=document.getElementById('status');el.textContent=text;el.hidden=!text;}
window.gm_authFailure=()=>status('Google Maps authorization failed. Check the map key, website restriction and billing.');
window.initRoadrunnerMap=function(){
 try{
  map=new google.maps.Map(document.getElementById('map'),{center:{lat:44.6497,lng:-93.2427},zoom:12,mapTypeControl:false,streetViewControl:false,fullscreenControl:false,gestureHandling:'greedy'});
  map.addListener('dragstart',()=>{userPanned=true;});
  status(''); if(pendingRoute) renderRoute(pendingRoute); if(pendingPosition) renderPosition(pendingPosition);
 }catch(e){status('Map initialization failed: '+e.message);}
};
window.setRoadrunnerRoute=function(data){pendingRoute=data;pendingPosition=null;if(map)renderRoute(data);return true;};
function renderRoute(data){
 if(line)line.setMap(null); markers.forEach(m=>m.setMap(null));markers=[];
 if(positionMarker){positionMarker.setMap(null);positionMarker=null;} cameraStarted=false; userPanned=false;
 if(!data.path.length)return;
 line=new google.maps.Polyline({map,path:data.path,strokeColor:'#1675D1',strokeWeight:6,strokeOpacity:0.95});
 const bounds=new google.maps.LatLngBounds();data.path.forEach(p=>bounds.extend(p));
 data.stops.forEach((p,i)=>{const marker=new google.maps.Marker({map,position:{lat:p.lat,lng:p.lng},title:p.name,label:String(i+1)});markers.push(marker);bounds.extend(marker.getPosition());});
 routeBounds=bounds; map.fitBounds(bounds,36);
}
window.setRoadrunnerPosition=function(p){pendingPosition=p;if(map)renderPosition(p);return true;};
function renderPosition(p){
 if(!positionMarker)positionMarker=new google.maps.Marker({map,position:p,title:'Current position',zIndex:999,icon:{path:google.maps.SymbolPath.CIRCLE,scale:7,fillColor:'#1675D1',fillOpacity:1,strokeColor:'white',strokeWeight:2}});
 else positionMarker.setPosition(p);
 following=p.follow!==false;
 if(following&&!userPanned){
  if(!cameraStarted){map.setZoom(17);cameraStarted=true;}
  map.panTo({lat:p.lat,lng:p.lng});
 }
}
window.setRoadrunnerFollow=function(enabled){following=enabled;userPanned=false;cameraStarted=false;if(pendingPosition){pendingPosition.follow=enabled;if(map)renderPosition(pendingPosition);}return true;};
window.showRoadrunnerWholeRoute=function(){if(map&&routeBounds)map.fitBounds(routeBounds,36);return true;};
</script>
<script async src="https://maps.googleapis.com/maps/api/js?key=__MAP_KEY__&amp;loading=async&amp;callback=initRoadrunnerMap" onerror="status('Google Maps could not load. Check your internet connection.')"></script>
</body></html>
""";
}
