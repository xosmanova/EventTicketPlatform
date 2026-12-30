// Opens connections to the SignalR hubs that stay open or come back until the page is left.
window.realtime = (function () {
    // Quick at first, then every 30 seconds. The random part spreads the browsers out after a server restart.
    const retryDelay = attempt => Math.min(30000, 1000 * 2 ** attempt) + Math.random() * 1000;

    /**
     * @param url The address of the hub.
     * @param handlers The functions for the messages of the hub, by name.
     * @param onConnected Runs after connecting and after every reconnect. A new connection has not joined any
     *     group and may have missed messages, so this joins the groups and reads the current state.
     */
    async function connect(url, handlers, onConnected) {
        const connection = new signalR.HubConnectionBuilder()
            .withUrl(url)
            .withAutomaticReconnect({ nextRetryDelayInMilliseconds: context => retryDelay(context.previousRetryCount) })
            .configureLogging(signalR.LogLevel.Error)
            .build();

        const ready = () => onConnected(connection).catch(error => console.error(error));

        for (const [name, handler] of Object.entries(handlers)) {
            connection.on(name, handler);
        }
        connection.onreconnected(ready);

        // The automatic reconnect only starts working after the first connection.
        for (let attempt = 0; connection.state !== signalR.HubConnectionState.Connected; attempt++) {
            try {
                await connection.start();
            } catch {
                await new Promise(resolve => setTimeout(resolve, retryDelay(attempt)));
            }
        }
        await ready();
    }

    /**
     * Joins a group and shows the state that the hub returns. A message that arrives in the meantime can be newer
     * than that state, so then the state is ignored.
     */
    function createFollower(show) {
        let messages = 0;
        return {
            onMessage(state) {
                messages++;
                show(state);
            },
            async join(connection, method, ...args) {
                const before = messages;
                const state = await connection.invoke(method, ...args);
                if (messages === before) {
                    show(state);
                }
            }
        };
    }

    return { connect, createFollower };
})();
