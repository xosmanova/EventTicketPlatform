(function () {
    const canvas = document.getElementById('sales-chart');
    const sales = JSON.parse(canvas.dataset.sales);
    const formatAzn = value => value.toLocaleString('en-US', { minimumFractionDigits: 2 }) + ' AZN';

    // The colors come from site.css and Bootstrap, so they follow the theme.
    function applyColors({ data, options }) {
        const styles = getComputedStyle(document.documentElement);
        const color = name => styles.getPropertyValue(name).trim();
        const { scales, plugins } = options;

        Object.assign(data.datasets[0], {
            backgroundColor: color('--app-chart-bar'),
            hoverBackgroundColor: color('--app-chart-bar-hover')
        });
        scales.x.ticks.color = scales.y.ticks.color = color('--bs-secondary-color');
        scales.y.grid.color = color('--bs-border-color');
        plugins.tooltip.backgroundColor = color('--bs-body-color');
        plugins.tooltip.titleColor = plugins.tooltip.bodyColor = color('--bs-body-bg');
    }

    const config = {
        type: 'bar',
        data: {
            labels: sales.labels,
            datasets: [{
                label: 'Revenue',
                data: sales.revenue,
                borderRadius: 4,
                maxBarThickness: 24
            }]
        },
        options: {
            maintainAspectRatio: false,
            // The tooltip opens anywhere in a day's column, so days with small bars are easy to reach.
            interaction: { mode: 'index', intersect: false },
            plugins: {
                legend: { display: false },
                tooltip: {
                    displayColors: false,
                    callbacks: {
                        label: item => formatAzn(item.parsed.y),
                        afterLabel: item => {
                            const count = sales.tickets[item.dataIndex];
                            return count + (count === 1 ? ' ticket' : ' tickets');
                        }
                    }
                }
            },
            scales: {
                x: { grid: { display: false }, ticks: { maxRotation: 0, autoSkipPadding: 16 } },
                y: { beginAtZero: true, border: { display: false }, grid: {}, ticks: { maxTicksLimit: 6 } }
            }
        }
    };

    applyColors(config);
    const chart = new Chart(canvas, config);

    document.addEventListener('themechange', function () {
        applyColors(chart);
        chart.update('none');
    });
})();
