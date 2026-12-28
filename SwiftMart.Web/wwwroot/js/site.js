const filters = document.querySelectorAll('[data-filter]');
const cards = document.querySelectorAll('[data-category]');
function filterProducts(category) {
    let count = 0;
    filters.forEach(button => button.setAttribute('aria-pressed', String(button.dataset.filter === category)));
    cards.forEach(card => {
        card.hidden = category !== 'All' && card.dataset.category !== category;
        if (!card.hidden) count++;
    });
    document.querySelector('#product-count').textContent = count + (count === 1 ? ' item' : ' items');
    document.querySelector('#empty-category').hidden = count > 0;
}
filters.forEach(button => button.addEventListener('click', () => filterProducts(button.dataset.filter)));
document.querySelector('[data-feature]')?.addEventListener('click', event => {
    filterProducts(event.currentTarget.dataset.feature);
    document.querySelector('.category-strip').scrollIntoView({block: 'start'});
});
