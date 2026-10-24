window.wsInterop = {
    initialize: function (dotNetObj) {
        const loc = window.location;
        const protocol = loc.protocol === "https:" ? "wss" : "ws";
        let wsUrl;
        if (loc.hostname === "localhost") {
            const port = protocol === "ws" ? "5135" : "7096"
            wsUrl = `${protocol}://localhost:${port}/ws`;
        } else {
            wsUrl = `${protocol}://${loc.hostname}:${loc.port}/ws`;
        }
        const ws = new WebSocket(wsUrl);

        ws.onopen = () => dotNetObj.invokeMethodAsync("OnOpen");
        ws.onclose = () => dotNetObj.invokeMethodAsync("OnClose");
        ws.onerror = () => dotNetObj.invokeMethodAsync("OnError");

        ws.onmessage = (event) => {
            if (typeof event.data === "string") {
                dotNetObj.invokeMethodAsync("OnMessageString", event.data);
            } else {
                event.data.arrayBuffer().then(buffer => {
                    const bytes = new Uint8Array(buffer);
                    dotNetObj.invokeMethodAsync("OnMessageBytes", bytes);
                });
            }
        };

        window.wsInterop.send = (msg) => ws.send(msg);
    }
};