const controls = document.getElementById('provider-controls');
const search = document.getElementById('provider-search');
const filter = document.getElementById('provider-filter');
const count = document.getElementById('provider-count');
const entries = document.querySelectorAll('#provider-directory li');

function normalise(value) {
  return value.toLowerCase().replace(/[^a-z0-9]/g, '');
}

function updateDirectory() {
  const query = normalise(search.value);
  const availability = filter?.value;
  let visible = 0;

  for (const entry of entries) {
    const name = normalise(entry.querySelector('.provider-name').textContent);
    const matchesAvailability = !availability || availability === entry.dataset.availability;
    entry.hidden = !name.includes(query) || !matchesAvailability;
    if (!entry.hidden) {
      visible += 1;
    }
  }

  const noMatches = availability
    ? 'No providers match. Try a different search or availability filter.'
    : 'No providers match. Try a different search.';
  count.textContent = visible === 0
    ? noMatches
    : 'Showing ' + visible + ' of ' + entries.length + ' providers.';
}

search.addEventListener('input', updateDirectory);
filter?.addEventListener('change', updateDirectory);
controls.hidden = false;
updateDirectory();
