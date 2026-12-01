const fs=require('fs');
const path=require('path');
const [newmanModule,directory]=process.argv.slice(2);
const newman=require(newmanModule);
const collection=JSON.parse(fs.readFileSync(path.join(directory,'results','TheSecret.API.runtime.postman_collection.json'),'utf8'));
const coverage=JSON.parse(fs.readFileSync(path.join(directory,'results','coverage.json'),'utf8'));
newman.run({collection,timeoutRequest:20000,reporters:[]},(error,summary)=>{
  if(error) throw error;
  const requests=summary.run.executions.map((execution,index)=>({
    number:index+1,name:execution.item.name,method:execution.request.method,
    path:execution.request.url.getPathWithQuery(),status:execution.response?.code??null,
    durationMs:execution.response?.responseTime??null,
    passed:!execution.requestError && (execution.assertions??[]).every(assertion=>!assertion.error),
    errors:[...(execution.requestError?[execution.requestError.message]:[]),...(execution.assertions??[]).filter(assertion=>assertion.error).map(assertion=>assertion.error.message)],
    diagnostic:execution.response && execution.response.code>=500
      ? execution.response.stream.toString('utf8').replace(/\beyJ[A-Za-z0-9_.-]+/g,'[redacted token]').split(/\r?\n/).find(line=>line.trim())?.slice(0,500) : null
  }));
  const report={...coverage,testedAtUtc:new Date().toISOString(),requestsPassed:requests.filter(request=>request.passed).length,
    requestsFailed:requests.filter(request=>!request.passed).length,requests};
  fs.writeFileSync(path.join(directory,'results','results.json'),JSON.stringify(report,null,2));
  const escape=value=>String(value??'').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
  fs.writeFileSync(path.join(directory,'results','results.html'),`<!doctype html><html><head><meta charset="utf-8"><title>TheSecret API checks</title><style>body{font:15px system-ui;margin:32px;color:#222}table{border-collapse:collapse;width:100%}th,td{border-bottom:1px solid #ddd;padding:8px;text-align:left;vertical-align:top}.fail{background:#fff0f0}code{font-size:12px}button{padding:8px;margin:0 8px 16px 0}</style></head><body><h1>TheSecret.API checks</h1><p>${report.coveredEndpoints}/${report.publishedEndpoints} endpoints covered · ${report.requestCount} sequential requests · ${report.requestsPassed} passed · ${report.requestsFailed} failed</p><p>Isolated SQL Express database and temporary API; application data was not modified.</p><button onclick="document.querySelectorAll('tr.pass').forEach(r=>r.hidden=!r.hidden)">Toggle passing requests</button><table><thead><tr><th>#</th><th>Request</th><th>Status</th><th>Result</th></tr></thead><tbody>${requests.map(request=>`<tr class="${request.passed?'pass':'fail'}"><td>${request.number}</td><td>${escape(request.name)}<br><code>${escape(request.method+' '+request.path)}</code></td><td>${request.status??'No response'}</td><td>${request.passed?'Passed':escape(request.errors.join('; '))}${request.diagnostic?'<br><code>'+escape(request.diagnostic)+'</code>':''}</td></tr>`).join('')}</tbody></table></body></html>`);
  for(const request of requests) console.log(`${String(request.number).padStart(3,'0')} ${request.passed?'PASS':'FAIL'} HTTP ${request.status} ${request.name}`);
  console.log(JSON.stringify({publishedEndpoints:report.publishedEndpoints,coveredEndpoints:report.coveredEndpoints,requests:report.requestCount,passed:report.requestsPassed,failed:report.requestsFailed},null,2));
  process.exitCode=report.requestsFailed?1:0;
});
