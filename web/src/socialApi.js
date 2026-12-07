import { json, request } from './api.js';

const userPath = (id) => `/api/users/${encodeURIComponent(id)}`;
const imagePath = (id) => `/api/social/images/${encodeURIComponent(id)}`;

function paged(path, page, signal, filters = {}) {
    const params = new URLSearchParams({ page, pageSize: 20, ...filters });
    return request(`${path}?${params}`, { signal });
}

export const getFeed = (scope, page, signal) => paged('/api/feed', page, signal, { scope });
export const getProfile = (signal) => request('/api/profile/me', { signal });
export const updateProfile = (profile) => request('/api/profile/me', json('PATCH', profile));
export const searchUsers = (query, page, signal) => paged('/api/users', page, signal, { query });
export const getUser = (id, signal) => request(userPath(id), { signal });
export const getGallery = (id, page, signal) => paged(`${userPath(id)}/images`, page, signal);
export const getFriends = (signal) => request('/api/friends', { signal });
export const getSuggestions = (query, signal) =>
    request(`/api/friends/suggestions?${new URLSearchParams({ query })}`, { signal });
export const addFriend = (login) => request('/api/friends', json('POST', { login }));
export const removeFriend = (id) =>
    request(`/api/friends/${encodeURIComponent(id)}`, { method: 'DELETE' });
export const setImageLike = (id, liked) =>
    request(`${imagePath(id)}/like`, { method: liked ? 'PUT' : 'DELETE' });
