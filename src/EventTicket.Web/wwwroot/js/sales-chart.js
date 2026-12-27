(function () {
    const canvas = document.getElementById('sales-chart');
    const sales = JSON.parse(canvas.dataset.sales);
    const formatAzn = value => value.toLocaleString('en-US', { minimumFractionDigits: 2 }) + ' AZN';

    new Chart(canvas, {
        type: 'bar',
        data: {
            labels: sales.labels,
            datasets: [{
                label: 'Revenue',
                data: sales.revenue,
                backgroundColor: '#4338ca',
                hoverBackgroundColor: '#312e81',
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
                y: { beginAtZero: true, border: { display: false }, grid: { color: '#e9ecef' }, ticks: { maxTicksLimit: 6 } }
            }
        }
    });
})();
