const STOCK_CODES = [
  '005935', '005930', '010120', '030200', '000660', '006400',
  '0219E0', '000270', '379800', '379810', '472150', '441640',
  '368590', '0162Z0', '438080', '438100', '490490', '458730'
].join(',');

export default {
  async fetch(request, env) {
    const url = new URL(request.url);

    if (url.pathname === '/api/stocks') {
      try {
        const res = await fetch(
          `https://polling.finance.naver.com/api/realtime/domestic/stock/${STOCK_CODES}`,
          {
            headers: {
              'User-Agent': 'Mozilla/5.0',
              'Accept': 'application/json'
            }
          }
        );
        const body = await res.text();
        return new Response(body, {
          status: res.status,
          headers: {
            'Content-Type': 'application/json; charset=utf-8',
            'Cache-Control': 'no-store',
            'Access-Control-Allow-Origin': '*'
          }
        });
      } catch (err) {
        return new Response(JSON.stringify({ error: String(err) }), {
          status: 502,
          headers: { 'Content-Type': 'application/json; charset=utf-8' }
        });
      }
    }

    return env.ASSETS.fetch(request);
  }
};
