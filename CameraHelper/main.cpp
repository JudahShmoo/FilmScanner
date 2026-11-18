#include "camera_helper.h"

#include <iostream>
#include <algorithm>
#include <array>
#include <memory>
#include <cstring>
#include <fstream>
#include <vector>
#include <mutex>
#include <condition_variable>
#include <chrono>
#include <cstdint>
#include <cstdlib>
#include <string>
#include <sys/mman.h>
#include <libcamera/libcamera.h>

extern "C"
{
	typedef void(*FrameCallback)(const uint8_t* data, int size, int width, int height);
	CameraSessionHandle* camera_session_create();
	void camera_session_destroy(CameraSessionHandle* session);
	int camera_session_initialize(CameraSessionHandle* session);
	int camera_session_open(CameraSessionHandle* session);
	int camera_session_set_callback(CameraSessionHandle* session, FrameCallback callback);
	int camera_session_start_streaming(CameraSessionHandle* session);
	void camera_session_close(CameraSessionHandle* session);
}

class CameraSession {
public:
	CameraSession() : cm_(std::make_unique<libcamera::CameraManager>()) {
	}

	~CameraSession() {
		close();
	}

	bool initialize() {
		int ret = cm_->start();
		if (ret) {
			std::cerr << "Failed to start camera manager: " << std::strerror(-ret) << std::endl;
			return false;
		}
		return true;
	}

	bool open() {
		auto rawCameras = cm_->cameras();
		if (rawCameras.empty()) {
			std::cerr << "No cameras found." << std::endl;
			return false;
		}

		camera_ = rawCameras[0];
		if (camera_->acquire()) {
			std::cerr << "Failed to acquire camera." << std::endl;
			return false;
		}

		auto config = camera_->generateConfiguration({ libcamera::StreamRole::Raw });
		if (!config || config->empty()) {
			std::cerr << "Failed to generate configuration." << std::endl;
			camera_->release();
			return false;
		}

		config->validate();
		if (camera_->configure(config.get()) < 0) {
			std::cerr << "Failed to configure camera." << std::endl;
			camera_->release();
			return false;
		}

		const auto& streamConfig = config->at(0);
		pixelFormat_ = streamConfig.pixelFormat.toString();
		width_ = streamConfig.size.width;
		height_ = streamConfig.size.height;
		stride_ = streamConfig.stride;

		std::cout << "Raw stream format: " << pixelFormat_ << std::endl;
		std::cout << "Raw stream size: " << streamConfig.size.toString() << std::endl;
		std::cout << "Raw stream stride: " << stride_ << std::endl;

		allocator_ = std::make_unique<libcamera::FrameBufferAllocator>(camera_);
		stream_ = config->at(0).stream();
		if (allocator_->allocate(stream_) < 0) {
			std::cerr << "Failed to allocate frame buffers." << std::endl;
			camera_->release();
			return false;
		}

		if (!mapBuffers()) {
			allocator_->free(stream_);
			allocator_.reset();
			camera_->release();
			camera_.reset();
			return false;
		}

		// Connect using the object pointer and member function
		camera_->requestCompleted.connect(this, &CameraSession::requestComplete);

		libcamera::ControlList startupControls(camera_->controls());
		startupControls.set(libcamera::controls::AeEnable, false);
		startupControls.set(libcamera::controls::ExposureTimeMode,
							libcamera::controls::ExposureTimeModeManual);
		startupControls.set(libcamera::controls::ExposureTime, exposureTimeUs_);
		const std::array<int64_t, 2> startupFrameDurationLimits{
			exposureTimeUs_, exposureTimeUs_ };
		startupControls.set(libcamera::controls::FrameDurationLimits,
							startupFrameDurationLimits);

		if (camera_->start(&startupControls) < 0) {
			std::cerr << "Failed to start camera." << std::endl;
			close();
			return false;
		}

		std::cout << "Camera opened and ready for continuous capture." << std::endl;
		return true;
	}

	void close() {
		if (camera_) {
			camera_->stop();
			camera_->requestCompleted.disconnect(this, &CameraSession::requestComplete);

			unmapBuffers();
			if (allocator_ && stream_) {
				allocator_->free(stream_);
			}
			allocator_.reset();
			stream_ = nullptr;
			camera_->release();
			camera_.reset();
		}

		if (cm_) {
			cm_->stop();
			cm_.reset();
		}
	}

	bool setCallback(FrameCallback callback)
	{
		callback_ = callback;
		return true;
	}

	bool startStreaming()
	{
		if (!camera_ || !stream_)
		{
			return false;
		}

		const auto& buffers = allocator_->buffers(stream_);

		for (const auto& buffer : buffers)
		{
			auto request = camera_->createRequest();

			if (!request)
			{
				return false;
			}

			if (request->addBuffer(stream_, buffer.get()) < 0)
			{
				return false;
			}

			if (camera_->queueRequest(request.get()) < 0)
			{
				return false;
			}

			requests_.push_back(
				std::move(request));
		}

		streaming_ = true;
		return true;
	}

private:
	struct MappedPlane {
		void* address = nullptr;
		std::size_t length = 0;
	};

	struct MappedBuffer {
		const libcamera::FrameBuffer* buffer = nullptr;
		std::vector<MappedPlane> planes;
	};

	bool mapBuffers() {
		for (const auto& buffer : allocator_->buffers(stream_)) {
			MappedBuffer& mappedBuffer = mappedBuffers_.emplace_back();
			mappedBuffer.buffer = buffer.get();

			for (const auto& plane : buffer->planes()) {
				void* address = mmap(nullptr, plane.length, PROT_READ, MAP_SHARED,
									plane.fd.get(), plane.offset);
				if (address == MAP_FAILED) {
					std::cerr << "Failed to map a raw frame buffer plane." << std::endl;
					unmapBuffers();
					return false;
				}
				mappedBuffer.planes.push_back({ address, plane.length });
			}
		}
		return true;
	}

	void unmapBuffers() {
		for (const MappedBuffer& mappedBuffer : mappedBuffers_) {
			for (const MappedPlane& plane : mappedBuffer.planes) {
				if (plane.address != nullptr) {
					munmap(plane.address, plane.length);
				}
			}
		}
		mappedBuffers_.clear();
	}

	void requestComplete(libcamera::Request* request)
	{
		if (request->status() != libcamera::Request::RequestComplete)
		{
			return;
		}

		auto bufferIt = request->buffers().find(stream_);

		if (bufferIt == request->buffers().end())
		{
			return;
		}

		const auto* buffer = bufferIt->second;

		auto mappedBufferIt = std::find_if(mappedBuffers_.begin(), mappedBuffers_.end(), [buffer](const MappedBuffer& mb)
		{
			return mb.buffer == buffer;
		});

		if (mappedBufferIt == mappedBuffers_.end())
		{
			return;
		}

		if (callback_)
		{
			for (const auto& plane : mappedBufferIt->planes)
			{
				const auto &metadata = buffer->metadata().planes[0];
				callback_(
					static_cast<const uint8_t*>(plane.address),
					static_cast<int>(plane.length),
					static_cast<int>(width_),
					static_cast<int>(height_));
			}
		}
		request->reuse(libcamera::Request::ReuseBuffers);

		camera_->queueRequest(request);
	}

	std::unique_ptr<libcamera::CameraManager> cm_;
	std::shared_ptr<libcamera::Camera> camera_;
	std::unique_ptr<libcamera::FrameBufferAllocator> allocator_;
	libcamera::Stream* stream_ = nullptr;

	std::string pixelFormat_;
	std::uint32_t width_ = 0;
	std::uint32_t height_ = 0;
	std::uint32_t stride_ = 0;

	FrameCallback callback_ = nullptr;
	std::vector<std::unique_ptr<libcamera::Request>> requests_;
	int frameCount_ = 0;
	bool streaming_ = false;

	static constexpr int exposureTimeUs_ = 9000;
	static constexpr int exposureToleranceUs_ = 100;
	std::vector<MappedBuffer> mappedBuffers_;
};

struct CameraSessionHandle {
	CameraSession session;
};

CameraSessionHandle* camera_session_create() {
	return new CameraSessionHandle();
}

void camera_session_destroy(CameraSessionHandle* session) {
	delete session;
}

int camera_session_initialize(CameraSessionHandle* session) {
	return session != nullptr && session->session.initialize() ? 1 : 0;
}

int camera_session_open(CameraSessionHandle* session) {
	return session != nullptr && session->session.open() ? 1 : 0;
}

void camera_session_close(CameraSessionHandle* session) {
	if (session != nullptr) {
		session->session.close();
	}
}

int camera_session_set_callback(CameraSessionHandle* session, FrameCallback callback)
{
	return session != nullptr && session->session.setCallback(callback) ? 1 : 0;
}

int camera_session_start_streaming(CameraSessionHandle* session)
{
	return session != nullptr && session->session.startStreaming() ? 1 : 0;
}